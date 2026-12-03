# Keubernetes setup

## 1. Prepare and rebuild the API image(we're gonna scale that)

First of all you're gonna need to publish the API on a host:
```bash
dotnet restore src/Warehouse.csproj

dotnet publish src/Warehouse.csproj \
  --configuration Release \
  --no-restore \
  --output docker-publish/api
```

The API dockerfile is already runtime only, so now you're gotta build it(the build should not execute `dotnet restore`):
```bash
docker compose build api
```

Then verify the API's state before enabling kubernetes:
```bash
curl -i http://localhost:5000/api/config
curl -i http://localhost:5000/health
```

## 2. Create an image tag for kubernetes

Execute the folowing command to tag previously built image:
```bash
docker --context desktop-linux tag \
  warehouse-api:latest \
  warehouse-api:lab9
```

Verify that both tags exist in Docker Desktop's image store:
```bash
docker --context desktop-linux image ls warehouse-api

docker --context desktop-linux image inspect \
  warehouse-api:lab9
```

## 3. Start the docker cluster and stop the API container

To fullfill this step execute:
```bash
docker compose up -d 
```

And after verifying that all containers have started, execute the folowing:
```bash
docker compose stop api
```

## 4. Install and enable Kubernetes

After you've installed kubernetes on your machine go to Docker Desktop app.

There navigate to:
```text
Kubernetes → Create cluster
```

Choose:
```text
Provisioning method: kind
```

It's important to have latest Docker Desktop version to avoid trubles

## 5. Verify the created cluster

To do this execute:
```bash
kubectl config use-context docker-desktop

kubectl cluster-info

kubectl get nodes
```

The node must show Ready before continuing

Notice that in `deployment.yaml` file `imagePullPolicy` field should be set to:
```text
IfNotPresent
```

## 6. Create the Kubernetes Secret

First confirm the PostgreSQL ports:
```bash
docker  compose ps postgres postgres-replica
```
The folowing command assumes that the main db runs on `5432` and the replica runs on `5433`:
```bash
kubectl create secret generic warehouse-secrets \
  --from-literal='ConnectionStrings__DefaultConnection=Host=host.docker.internal:5432,host.docker.internal:5433;Database=warehouse_db;Username=dct_user;Password=dct_password;Timeout=3;Command Timeout=30;Host Recheck Seconds=2;Load Balance Hosts=false' \
  --from-literal='ConnectionStrings__PrimaryNode=Host=host.docker.internal;Port=5432;Database=warehouse_db;Username=dct_user;Password=dct_password' \
  --from-literal='ConnectionStrings__ReplicaNode=Host=host.docker.internal;Port=5433;Database=warehouse_db;Username=dct_user;Password=dct_password'
```

Verify these secrets without printing out the values:
```bash
kubectl get secret warehouse-secrets
```

## 7. Apply the manifests

From the Warehouse directory execute the folowing:
```bash
kubectl apply -f k8s/configmap.yaml
kubectl apply -f k8s/deployment.yaml
kubectl apply -f k8s/service.yaml
```

Check the created objects:
```bash
kubectl get configmap
kubectl get deployments
kubectl get pods
kubectl get services
```

Diagnose deployment with this:
```bash
kubectl get pods -l app=warehouse-api
```
Or with this command:
```bash
kubectl rollout status deployment/warehouse-api --timeout=180s
```

## 8. Access the API through the Service

First forward ports in the separate terminal(and keep this terminal open):
```bash
kubectl port-forward service/warehouse-api 8080:8080
```

In another terminal attempt to send some requests:
```text
curl -i http://localhost:8080/health
curl -i http://localhost:8080/api/config
```

You can also use swagger in your browser at:
```text
http://localhost:8080/swagger
```
Execute some CRUD operations to test that everything is working

## 9. Scale

To scale from 1 to 3 replicas execute the folowing:
```bash
kubectl scale deployment warehouse-api --replicas=3

kubectl rollout status deployment/warehouse-api

kubectl get deployment warehouse-api
kubectl get pods -l app=warehouse-api -o wide
```

There should be three runnign pods

Test the API again through the same Service:
```text
curl -i http://localhost:8080/health
```

## 10. Reduce the number of instances
Execute the folowing:
```bash
kubectl scale deployment warehouse-api --replicas=2

kubectl rollout status deployment/warehouse-api

kubectl get pods -l app=warehouse-api
```

There should be two Pods now

## 11. Test automatic recovery

List the pods:
```bash
kubectl get pods -l app=warehouse-api
```

Delete one:
```bash
kubectl delete pod <pod-name>
```

Immidiately watch the result:
```bash
kubectl get pods -l app=warehouse-api -w
```

The deleted Pod disappears and the Deployment creates a replacement. Press `Ctrl+C` and the new Pod reaches `Running` state

Confirm:
```bash
kubectl get deployment warehouse-api
kubectl get pods -l app=warehouse-api
```


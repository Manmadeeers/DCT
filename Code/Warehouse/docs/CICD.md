# CI/CD pipeline setup instruction

## 1. Envirnonment and Jenkins setup

### 1. Start a new Kubernetes cluster
Go to Docker Desktop and at kubernetes tab press:
```text
Settings → Kubernetes
```

After that it's necessary to check a cluster state:
```bash
kubectl cluster-info
kubectl get nodes
```
State should be `Ready`

### 2. Check the application
Publish application locally:
```bash
dotnet publish src/Warehouse.csproj \
  --configuration Release \
  --no-restore \
  --output docker-publish/api \
  -p:EnableProjectDataOnBuild=false
```

After that we need to run the environment in Docker:
```bash
docker --context desktop-linux compose up -d
docker --context desktop-linux compose ps
```

Check the API afterwards:
```bash
curl -i http://localhost:5000/api/config
curl -i http://localhost:5000/health
```

And after that we'll needa stop the API container to move it to a Kubernetes cluster later:
```bash
docker --context desktop-linux compose stop api
```

### 3. Run Jenkins
In a separate terminal in a directory where jenkins.war file is located(considering that Jenkins is already installed and configured) run Jenkins on port `8081`(port `8080` will be taken by the Kubernetes service)
```bash
JENKINS_HOME=/home/manmad/jenkins-lab/home \
java -jar jenkins.war --httpPort=8081
```

Or here's the option to run Jenkins with a clean env if something goes wrong:
```bash
env \
  -u CustomAfterMicrosoftCommonTargets \
  -u CustomAfterMicrosoftCommonCrossTargetingTargets \
  -u BuildXChainedAfterTargets \
  -u BuildXChainedCrossTargetingTargets \
  -u EnableProjectDataOnBuild \
  JENKINS_HOME=/home/manmad/jenkins-lab/home \
  java -jar /home/manmad/jenkins-lab/jenkins.war --httpPort=8081
```

After that go to browser and open `http://localhost:8081`, Jenkins control panel should be there. It's gonna ask for an admin password. To acquire it run the folowing command:
```bash
cat /home/manmad/jenkins-lab/home/secrets/initialAdminPassword
```

In a settings master click `Install suggested plugins`. There do the folowing:
#### 1. Create a local admin
#### 2. Open `Manage Jenkins->Plugins->Installed` and make sure that `Pipeline` and 'Git' plugins are installed


Now when we've done this there already should be a `Jenkinsfile` in a Warehouse directory.

### 4. Create Jenkins pipeline

In Jenkins web interface:

1. Press `New Item`
2. Name it `warehouse-pipeline`
3. Choose `pipeline` and press `Ok`
4. In `pipeline` section set:
    - `Definition`: `Pipeline script from SCM;`
    - `SCM`: `Git`;
    - `Repository URL`: `https://github.com/Manmadeeers/DCT.git`;
    - `Credentials`: `None`;
    - `Branch Specifier`: `*/main`;
    - `Script Path`: `Code/Warehouse/Jenkinsfile`.
5. Press `Save`
6. Press `Build now`

After thet click the Build, open `Console Output` and check that in the very bottom there's a `success` message.

## 2. CI

To demostrate the successfull Jenkins response we've added `appVersion` variable in `Program.cs` of the API. Commited it and in Jenkins `git log -1 --oneline` command should return the last commit message that was processed by the pipeline

To demonstrate the unsuccessfull Jenkins response we've added intentionally failing test in the `end` of `OperationsTests.cs` file, commited it and in the Jenkins web interface the `Test` stage should now fail. After that it was commeted and the normally working version was commited again/

## 3. Docker image creation

In this part we've added `package` stage in `Jenkinsfile`. After that we can verify the built container image with the folowing comands:
```bash
docker --context desktop-linux image ls warehouse-api
docker --context desktop-linux image inspect warehouse-api:<номер-сборки>
```

## 3. Kubernetes deployment

From a directory with `docker-compose.yaml` file run:
```bash
docker --context desktop-linux compose up -d
docker --context desktop-linux compose stop api
docker --context desktop-linux compose ps
```

After that check the kubernetes clister secrets:
```bash
kubectl --context docker-desktop get secret warehouse-secrets
```

If the secret is missing create it with a command from previous lab:
```bash
kubectl --context docker-desktop create secret generic warehouse-secrets \
  --from-literal='ConnectionStrings__DefaultConnection=Host=host.docker.internal:5432,host.docker.internal:5433;Database=warehouse_db;Username=dct_user;Password=dct_password;Timeout=3;Command Timeout=30;Host Recheck Seconds=2;Load Balance Hosts=false' \
  --from-literal='ConnectionStrings__PrimaryNode=Host=host.docker.internal;Port=5432;Database=warehouse_db;Username=dct_user;Password=dct_password' \
  --from-literal='ConnectionStrings__ReplicaNode=Host=host.docker.internal;Port=5433;Database=warehouse_db;Username=dct_user;Password=dct_password'
```

Apply kubernetes manifests afterwards:
```bash
kubectl --context docker-desktop apply -f k8s/configmap.yaml
kubectl --context docker-desktop apply -f k8s/deployment.yaml
kubectl --context docker-desktop apply -f k8s/service.yaml
```

After that we've added `Deploy` stage in `Jenkinsfile`. You can check the deployment status with the folowing commands:
```bash
kubectl --context docker-desktop get deployment warehouse-api
kubectl --context docker-desktop get pods -l app=warehouse-api
kubectl --context docker-desktop get service warehouse-api
```

And here's the command to check the image that's being used by a kubernetes cluster:
```bash
kubectl --context docker-desktop get deployment warehouse-api \
  -o jsonpath='{.spec.template.spec.containers[0].image}{"\n"}'
```

To check that the Kubernetes cluster is accessible via Service in a separate terminal forward the necessary port:
```bash
kubectl --context docker-desktop \
  port-forward service/warehouse-api 8080:8080
```

And in other terminal send some requests:
```bash
curl -i http://localhost:8080/health
curl -i http://localhost:8080/api/config
```


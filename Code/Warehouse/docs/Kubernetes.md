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



targetScope = 'resourceGroup'

@secure()
param applicationInsightsConnectionString string
param environmentName string
param linuxFxVersion string
param location string
param resourceNamePrefix string
param skuName string
param tags object
param webAppName string

var grpcPort = 8585

resource appServicePlan 'Microsoft.Web/serverfarms@2025-03-01' = {
  name: 'plan-${resourceNamePrefix}'
  location: location
  kind: 'linux'
  tags: tags
  sku: {
    name: skuName
    capacity: 1
  }
  properties: {
    reserved: true
  }
}

// The App Service frontend terminates TLS and forwards native gRPC to the
// HTTP/2-only port. REST and gRPC-Web share the HTTP/1.1 listener.
resource appService 'Microsoft.Web/sites@2025-03-01' = {
  name: webAppName
  location: location
  kind: 'app,linux'
  tags: tags
  properties: {
    clientAffinityEnabled: false
    httpsOnly: true
    serverFarmId: appServicePlan.id
    siteConfig: {
      alwaysOn: true
      healthCheckPath: '/health'
      appSettings: [
        {
          name: 'HTTP20_ONLY_PORT'
          value: string(grpcPort)
        }
        {
          name: 'Kestrel__Endpoints__Http__Url'
          value: 'http://0.0.0.0:8080'
        }
        {
          name: 'Kestrel__Endpoints__Http__Protocols'
          value: 'Http1'
        }
        {
          name: 'Kestrel__Endpoints__Grpc__Url'
          value: 'http://0.0.0.0:${grpcPort}'
        }
        {
          name: 'Kestrel__Endpoints__Grpc__Protocols'
          value: 'Http2'
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: applicationInsightsConnectionString
        }
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: environmentName == 'prod' ? 'Production' : environmentName == 'staging' ? 'Staging' : 'Development'
        }
      ]
      ftpsState: 'Disabled'
      http20Enabled: true
      http20ProxyFlag: 2
      webSocketsEnabled: false
      linuxFxVersion: linuxFxVersion
      minTlsVersion: '1.2'
    }
  }
}

output appServiceName string = appService.name
output appServiceUrl string = 'https://${appService.properties.defaultHostName}'

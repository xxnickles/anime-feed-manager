@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Storage account name')
param storageAccountName string

@description('Application Insights connection string')
param appInsightsConnectionString string

@description('SignalR Service name')
param signalRName string

@description('Passwordless public API key')
#disable-next-line secure-secrets-in-params // Public key: rendered into every page
param passwordlessApiKey string

@secure()
@description('Passwordless API secret')
param passwordlessApiSecret string

@description('Custom hostname to bind with a managed certificate; empty skips the binding')
param customHostName string = ''

var hasCustomHost = !empty(customHostName)

// Load shared variables
var config = loadJsonContent('shared-variables.json')

// Reference to existing storage account
resource storageAccount 'Microsoft.Storage/storageAccounts@2026-06-01' existing = {
  name: storageAccountName
}

resource signalR 'Microsoft.SignalRService/signalR@2024-03-01' existing = {
  name: signalRName
}

// RBAC Role Definition IDs
var storageBlobDataContributorRole = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
var storageQueueDataContributorRole = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
var storageTableDataContributorRole = '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
var signalRServiceOwnerRole = '7e4f1700-ea5a-4f59-8f37-079cfe29dce3'

// App Service Plan for the Web App
resource webPlan 'Microsoft.Web/serverfarms@2025-03-01' = {
  name: config.webPlanName
  location: location
  kind: 'linux'
  sku: {
    name: 'B2'
    tier: 'Basic'
  }
  properties: {
    reserved: true
  }
}

// Web App (Blazor SSR)
resource webApp 'Microsoft.Web/sites@2025-03-01' = {
  name: config.webAppName
  location: location
  kind: 'app,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: webPlan.id
    reserved: true
    siteConfig: {
      linuxFxVersion: 'dotnet|11'
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      http20Enabled: true
      alwaysOn: false
      healthCheckPath: '/health'
      appSettings: concat(hasCustomHost ? [
        {
          name: 'WebApp__CustomHostName'
          value: customHostName
        }
      ] : [], [
        {
          name: 'ConnectionStrings__BlobConnection'
          value: 'https://${storageAccountName}.blob.${environment().suffixes.storage}'
        }
        {
          name: 'ConnectionStrings__QueueConnection'
          value: 'https://${storageAccountName}.queue.${environment().suffixes.storage}'
        }
        {
          name: 'ConnectionStrings__TablesConnection'
          value: 'https://${storageAccountName}.table.${environment().suffixes.storage}'
        }
        {
          name: 'Passwordless__ApiKey'
          value: passwordlessApiKey
        }
        {
          name: 'Passwordless__ApiSecret'
          value: passwordlessApiSecret
        }
        {
          name: 'ConnectionStrings__signalr'
          value: 'Endpoint=https://${signalR.properties.hostName};AuthType=azure.msi;Version=1.0;'
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsightsConnectionString
        }
      ])
    }
    httpsOnly: true
  }
}

// RBAC: Storage Blob Data Contributor for Web App
resource blobRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, webApp.id, storageBlobDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributorRole)
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: Storage Queue Data Contributor for Web App
resource queueRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, webApp.id, storageQueueDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageQueueDataContributorRole)
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: Storage Table Data Contributor for Web App
resource tableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, webApp.id, storageTableDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageTableDataContributorRole)
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: SignalR Service Owner for Web App (serverless negotiation needs auth/accessKey plus REST group sync)
resource signalRRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(signalR.id, webApp.id, signalRServiceOwnerRole)
  scope: signalR
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', signalRServiceOwnerRole)
    principalId: webApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// Custom domain: the managed certificate needs the hostname bound first, so bind without TLS,
// issue the certificate, then rebind with SNI (a module, as a resource can't be declared twice).
// Prerequisite DNS: CNAME to the default hostname + asuid TXT verification record.
resource customHostBinding 'Microsoft.Web/sites/hostNameBindings@2025-03-01' = if (hasCustomHost) {
  parent: webApp
  name: customHostName
  properties: {
    siteName: webApp.name
    hostNameType: 'Verified'
    customHostNameDnsRecordType: 'CName'
    sslState: 'Disabled'
  }
}

resource customHostCertificate 'Microsoft.Web/certificates@2025-03-01' = if (hasCustomHost) {
  name: '${customHostName}-${webPlan.name}'
  location: location
  properties: {
    serverFarmId: webPlan.id
    canonicalName: customHostName
  }
  dependsOn: [
    customHostBinding
  ]
}

module customHostSni 'custom-host-sni.bicep' = if (hasCustomHost) {
  name: 'custom-host-sni'
  params: {
    webAppName: webApp.name
    hostName: customHostName
    certificateThumbprint: customHostCertificate!.properties.thumbprint
  }
}

// Outputs
output webAppName string = webApp.name
output webAppUrl string = hasCustomHost ? 'https://${customHostName}' : 'https://${webApp.properties.defaultHostName}'
output webPlanId string = webPlan.id

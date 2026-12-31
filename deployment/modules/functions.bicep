@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Storage account name')
param storageAccountName string

@description('Application Insights connection string')
param appInsightsConnectionString string

@description('SMTP host (STARTTLS required)')
param smtpHost string = 'smtp.resend.com'

@description('SMTP STARTTLS submission port')
param smtpPort int = 587

@description('SMTP username')
param smtpUsername string = 'resend'

@secure()
@description('SMTP password (Resend API key)')
param smtpPassword string

@description('Notification sender email address')
param smtpFromEmail string

@description('Notification sender display name')
param smtpFromName string = 'Anime Feed Manager'

@description('Cron schedule for feed notifications (NCrontab 6-field format)')
param feedNotificationSchedule string = '0 0 * * * *'

@description('Cron schedule for library scraping (NCrontab 6-field format)')
param scrapingSchedule string = '0 0 4 * * 6'

@description('Cron schedule for the extra library scraping at each season start; must not overlap scrapingSchedule (NCrontab 6-field format)')
param seasonRushScrapingSchedule string = '0 0 4 1-20 1,4,7,10 0-5'

@description('Cron schedule for automated series binding (NCrontab 6-field format)')
param automatedBindingSchedule string = '0 20 5 * * *'

@description('Cron schedule for nyaa feed settlement (NCrontab 6-field format)')
param feedSettlementSchedule string = '0 40 6 * * *'

@description('Cron schedule for expired email link cleanup (NCrontab 6-field format)')
param emailLinkCleanupSchedule string = '0 0 7 * * *'

@description('Public web app URL: SignalR CORS and email links')
param webAppUrl string

// Load shared variables
var config = loadJsonContent('shared-variables.json')

// RBAC Role Definition IDs
var storageBlobDataContributorRole = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
var storageQueueDataContributorRole = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
var storageTableDataContributorRole = '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
var storageAccountContributorRole = '17d1049b-9a84-46fb-8f53-869881c3d3ab'
var signalRRestApiOwnerRole = 'fd53cd77-2268-407a-8f46-7e7863d0f521'

// Reference to existing storage account
resource storageAccount 'Microsoft.Storage/storageAccounts@2026-06-01' existing = {
  name: storageAccountName
}

// App Service Plan for Functions (Flex Consumption)
resource functionsPlan 'Microsoft.Web/serverfarms@2025-03-01' = {
  name: config.functionsPlanName
  location: location
  kind: 'functionapp'
  sku: {
    tier: 'FlexConsumption'
    name: 'FC1'
  }
  properties: {
    reserved: true
  }
}

// Function App (Flex Consumption)
resource functionApp 'Microsoft.Web/sites@2025-03-01' = {
  name: config.functionAppName
  location: location
  kind: 'functionapp,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: functionsPlan.id
    httpsOnly: true
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storageAccount.properties.primaryEndpoints.blob}deployments'
          authentication: {
            type: 'SystemAssignedIdentity'
          }
        }
      }
      scaleAndConcurrency: {
        maximumInstanceCount: 100
        instanceMemoryMB: 2048
      }
      runtime: {
        name: 'dotnet-isolated'
        version: '11.0'
      }
      siteUpdateStrategy: {
        type: 'RollingUpdate'
      }
    }
    siteConfig: {
      minTlsVersion: '1.2'
      http20Enabled: true
    }
  }
}

// App Settings (separate resource for Flex Consumption)
resource functionAppSettings 'Microsoft.Web/sites/config@2025-03-01' = {
  parent: functionApp
  name: 'appsettings'
  properties: {
    // Host storage (managed identity)
    AzureWebJobsStorage__accountName: storageAccountName

    // Storage connections for Aspire SDK clients
    // Uses explicit Aspire configuration sections instead of ConnectionStrings__* format
    //
    // WHY NOT ConnectionStrings__*?
    // Azure Functions triggers check ConnectionStrings__<name> BEFORE <name>__queueServiceUri
    // If ConnectionStrings__QueueConnection exists, triggers try to parse the URI as a connection string
    // and fail with "Settings must be of the form 'name=value'"
    //
    // Aspire SDK client lookup order:
    // 1. ConnectionStrings:<name> (we skip this to avoid trigger conflicts)
    // 2. Aspire:Azure:Storage:Blobs:<name>:ServiceUri (we use this)
    Aspire__Azure__Storage__Blobs__BlobConnection__ServiceUri: 'https://${storageAccountName}.blob.${environment().suffixes.storage}'
    Aspire__Azure__Storage__Queues__QueueConnection__ServiceUri: 'https://${storageAccountName}.queue.${environment().suffixes.storage}'
    Aspire__Azure__Data__Tables__TablesConnection__ServiceUri: 'https://${storageAccountName}.table.${environment().suffixes.storage}'

    // Azure Functions trigger connections (managed identity format)
    // Queue triggers use Connection = "QueueConnection" which looks for __queueServiceUri
    QueueConnection__queueServiceUri: 'https://${storageAccountName}.queue.${environment().suffixes.storage}'

    // Prefix matches the SignalROutput ConnectionStringSetting
    SignalRConnectionString__serviceUri: 'https://${signalR.properties.hostName}'
    SignalRConnectionString__credential: 'managedidentity'
    WebApp__BaseUrl: webAppUrl
    Smtp__Host: smtpHost
    Smtp__Port: string(smtpPort)
    Smtp__Username: smtpUsername
    Smtp__Password: smtpPassword
    Smtp__FromEmail: smtpFromEmail
    Smtp__FromName: smtpFromName
    APPLICATIONINSIGHTS_CONNECTION_STRING: appInsightsConnectionString
    FeedNotificationSchedule: feedNotificationSchedule
    ScrapingSchedule: scrapingSchedule
    SeasonRushScrapingSchedule: seasonRushScrapingSchedule
    AutomatedBindingSchedule: automatedBindingSchedule
    FeedSettlementSchedule: feedSettlementSchedule
    EmailLinkCleanupSchedule: emailLinkCleanupSchedule
  }
}

// SignalR Service
resource signalR 'Microsoft.SignalRService/signalR@2024-03-01' = {
  name: config.signalRName
  location: location
  sku: {
    name: 'Free_F1'
    tier: 'Free'
    capacity: 1
  }
  kind: 'SignalR'
  properties: {
    features: [
      {
        flag: 'ServiceMode'
        value: 'Serverless'
      }
    ]
    cors: {
      allowedOrigins: [
        webAppUrl
      ]
    }
  }
}

// RBAC: Storage Blob Data Contributor for Function App
resource blobRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, functionApp.id, storageBlobDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributorRole)
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: Storage Queue Data Contributor for Function App
resource queueRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, functionApp.id, storageQueueDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageQueueDataContributorRole)
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: Storage Table Data Contributor for Function App
resource tableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, functionApp.id, storageTableDataContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageTableDataContributorRole)
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: Storage Account Contributor for Function App (needed for deployment container access)
resource storageAccountRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, functionApp.id, storageAccountContributorRole)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageAccountContributorRole)
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// RBAC: SignalR REST API Owner for Function App (output binding sends)
resource signalRRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(signalR.id, functionApp.id, signalRRestApiOwnerRole)
  scope: signalR
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', signalRRestApiOwnerRole)
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// Outputs
output functionAppName string = functionApp.name
output signalRName string = signalR.name

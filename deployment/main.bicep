@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Notification sender email address')
param smtpFromEmail string

@secure()
@description('SMTP password (Resend API key)')
param smtpPassword string

@description('Passwordless public API key')
#disable-next-line secure-secrets-in-params // Public key: rendered into every page
param passwordlessApiKey string

@secure()
@description('Passwordless API secret')
param passwordlessApiSecret string

@description('Notification sender display name')
param smtpFromName string = 'Anime Feed Manager'

@description('Cron schedule for feed notifications (NCrontab 6-field format)')
param feedNotificationSchedule string = '0 0 * * * *'

@description('Cron schedule for library scraping (NCrontab 6-field format)')
param scrapingSchedule string = '0 0 0 * * *'

@description('Cron schedule for automated series binding (NCrontab 6-field format)')
param automatedBindingSchedule string = '0 20 5 * * *'

@description('Cron schedule for nyaa feed settlement (NCrontab 6-field format)')
param feedSettlementSchedule string = '0 40 6 * * *'

@description('Cron schedule for expired recovery link cleanup (NCrontab 6-field format)')
param recoveryLinkCleanupSchedule string = '0 0 7 * * *'

@description('Custom hostname for the web app (DNS must already point at it); empty keeps the default hostname only')
param customHostName string = ''

var webAppUrl = empty(customHostName)
  ? 'https://${loadJsonContent('modules/shared-variables.json').webAppName}.azurewebsites.net'
  : 'https://${customHostName}'

// Deploy common resources (Storage Account, Application Insights)
module common 'modules/common.bicep' = {
  name: 'common'
  params: {
    location: location
  }
}

// Deploy Functions (Function App, SignalR, RBAC)
module functions 'modules/functions.bicep' = {
  name: 'functions'
  params: {
    location: location
    storageAccountName: common.outputs.storageAccountName
    appInsightsConnectionString: common.outputs.appInsightsConnectionString
    smtpFromEmail: smtpFromEmail
    smtpPassword: smtpPassword
    smtpFromName: smtpFromName
    feedNotificationSchedule: feedNotificationSchedule
    scrapingSchedule: scrapingSchedule
    automatedBindingSchedule: automatedBindingSchedule
    feedSettlementSchedule: feedSettlementSchedule
    recoveryLinkCleanupSchedule: recoveryLinkCleanupSchedule
    webAppUrl: webAppUrl
  }
}

// Deploy Blazor Web App (App Service Plan, App Service, RBAC)
module blazorApp 'modules/blazor-app.bicep' = {
  name: 'blazor-app'
  params: {
    location: location
    storageAccountName: common.outputs.storageAccountName
    appInsightsConnectionString: common.outputs.appInsightsConnectionString
    signalRName: functions.outputs.signalRName
    passwordlessApiKey: passwordlessApiKey
    passwordlessApiSecret: passwordlessApiSecret
    customHostName: customHostName
  }
}

// Outputs
output storageAccountName string = common.outputs.storageAccountName
output functionAppName string = functions.outputs.functionAppName
output webAppName string = blazorApp.outputs.webAppName
output webAppUrl string = blazorApp.outputs.webAppUrl
output signalRName string = functions.outputs.signalRName

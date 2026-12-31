@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Notification sender email address')
param smtpFromEmail string

@secure()
@description('SMTP password (Resend API key)')
param smtpPassword string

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
    seasonRushScrapingSchedule: seasonRushScrapingSchedule
    automatedBindingSchedule: automatedBindingSchedule
    feedSettlementSchedule: feedSettlementSchedule
    emailLinkCleanupSchedule: emailLinkCleanupSchedule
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
    customHostName: customHostName
  }
}

// Outputs
output storageAccountName string = common.outputs.storageAccountName
output functionAppName string = functions.outputs.functionAppName
output webAppName string = blazorApp.outputs.webAppName
output webAppUrl string = blazorApp.outputs.webAppUrl
output signalRName string = functions.outputs.signalRName

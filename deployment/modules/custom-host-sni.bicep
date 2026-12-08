@description('Web app the hostname is bound to')
param webAppName string

@description('Custom hostname to secure')
param hostName string

@description('Thumbprint of the certificate issued for the hostname')
param certificateThumbprint string

resource webApp 'Microsoft.Web/sites@2025-03-01' existing = {
  name: webAppName
}

// SNI only: IP-based SSL is billed per certificate.
resource binding 'Microsoft.Web/sites/hostNameBindings@2025-03-01' = {
  parent: webApp
  name: hostName
  properties: {
    siteName: webAppName
    hostNameType: 'Verified'
    customHostNameDnsRecordType: 'CName'
    sslState: 'SniEnabled'
    thumbprint: certificateThumbprint
  }
}

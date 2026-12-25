// Base of the app on Azure App Service (Linux): monitoring, plan, the web host with a managed identity, Azure SQL with Entra-only sign-in.
// One deployment per environment: az deployment group create -g <rg> -f infra/main.bicep -p infra/<env>.bicepparam
// Plain resources (no registry download), so the base builds offline; move to Azure Verified Modules when the project grows.
// Add what the app needs next to it (Key Vault, Service Bus, Storage) in its own file and module; keep names per CAF (skill azure-bicep).
targetScope = 'resourceGroup'

@description('The app name; resources are named <type>-<app>-<environment>.')
param appName string = 'ModeratoApp'

@description('The environment: tst, acc or prd (ADR-0046).')
@allowed(['tst', 'acc', 'prd'])
param environment string

param location string = resourceGroup().location

@description('App Service plan SKU: B1 is enough for a test environment, P1v3 or larger for production.')
param planSku string = 'B1'

@description('Object id of the Entra group (or user) that administers the SQL server. Entra-only: there is no SQL login.')
param sqlAdminObjectId string

@description('Name of that Entra group, shown on the server.')
param sqlAdminName string

var suffix = toLower('${appName}-${environment}')
var tags = {
  app: appName
  environment: environment
}

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${suffix}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${suffix}'
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspace.id
  }
}

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'asp-${suffix}'
  location: location
  tags: tags
  kind: 'linux'
  sku: { name: planSku }
  properties: { reserved: true }
}

resource web 'Microsoft.Web/sites@2024-04-01' = {
  name: 'app-${suffix}'
  location: location
  tags: tags
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: false
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|11.0'
      alwaysOn: planSku != 'F1'
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      http20Enabled: true
      healthCheckPath: '/health/ready'
      appSettings: [
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
        //#if (authLocal)
        { name: 'KeyVault__Uri', value: vault.properties.vaultUri }
        //#endif
        { name: 'ASPNETCORE_ENVIRONMENT', value: environment == 'prd' ? 'Production' : 'Staging' }
      ]
    }
  }
}

//#if (authLocal)
// The secrets of the app, such as the pepper of the stored passwords (README, Local accounts): a deleted one can be restored for 90 days.
resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'kv-${uniqueString(resourceGroup().id)}-${environment}'   // unique in Azure, at most 24 characters
  location: location
  tags: tags
  properties: {
    tenantId: tenant().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: true
  }
}

var keyVaultSecretsUser = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')

resource webReadsSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, web.id, keyVaultSecretsUser)
  properties: {
    principalId: web.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: keyVaultSecretsUser
  }
}

resource vaultLogs 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  scope: vault
  name: 'audit'
  properties: {
    workspaceId: workspace.id
    logs: [{ categoryGroup: 'audit', enabled: true }]
  }
}
//#endif

resource sql 'Microsoft.Sql/servers@2023-08-01' = {
  name: 'sql-${suffix}'
  location: location
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    administrators: {
      administratorType: 'ActiveDirectory'
      principalType: 'Group'
      login: sqlAdminName
      sid: sqlAdminObjectId
      tenantId: tenant().tenantId
      azureADOnlyAuthentication: true
    }
  }
}

// The services of the same subscription (the web app) reach the server; tighten with a private endpoint when the project asks for it.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sql
  name: 'AllowAzureServices'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

// Auditing to Log Analytics (PSRule Azure.SQL.Auditing): the server audits through a diagnostic setting on master.
resource auditing 'Microsoft.Sql/servers/auditingSettings@2023-08-01' = {
  parent: sql
  name: 'default'
  properties: { state: 'Enabled', isAzureMonitorTargetEnabled: true }
}

resource masterDatabase 'Microsoft.Sql/servers/databases@2023-08-01' existing = {
  parent: sql
  name: 'master'
}

resource auditLogs 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  scope: masterDatabase
  name: 'audit'
  properties: {
    workspaceId: workspace.id
    logs: [{ category: 'SQLSecurityAuditEvents', enabled: true }]
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sql
  name: toLower(appName)
  location: location
  tags: tags
  sku: { name: 'GP_S_Gen5_1', tier: 'GeneralPurpose' }
  properties: {
    autoPauseDelay: environment == 'prd' ? -1 : 60
    minCapacity: json('0.5')
  }
}

output webAppName string = web.name
output webAppHost string = web.properties.defaultHostName
output webAppPrincipalId string = web.identity.principalId
output sqlServerFqdn string = sql.properties.fullyQualifiedDomainName
output databaseName string = database.name
//#if (authLocal)
output keyVaultName string = vault.name
//#endif

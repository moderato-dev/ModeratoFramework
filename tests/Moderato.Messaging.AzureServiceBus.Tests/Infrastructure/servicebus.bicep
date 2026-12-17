// Example: the Service Bus entities of an app, declared from the topology JSON the app's convention test keeps in sync with its
// messaging registry (ServiceBusTopology.FindDifferences). Bicep is the source of truth; the app gets data rights only.

@description('The namespace: CAF name with the environment as postfix, e.g. sbns-shop-prd-weu-001.')
param namespaceName string

param location string = resourceGroup().location

@description('Principal ID of the app\'s user-assigned managed identity.')
param appPrincipalId string

var topology = loadJsonContent('servicebus-topology.json')

// Built-in roles: send and receive, never Manage (the app does not create entities in Azure).
var dataSender = '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
var dataReceiver = '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'

resource namespace 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: namespaceName
  location: location
  sku: {
    name: 'Standard' // topics need Standard or Premium
    tier: 'Standard'
  }
  properties: {
    disableLocalAuth: true // managed identity only: no SAS keys or connection strings
    minimumTlsVersion: '1.2'
  }
}

resource topics 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = [for topic in topology.topics: {
  parent: namespace
  name: topic.name
  properties: topic.properties
}]

resource subscriptions 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = [for subscription in topology.subscriptions: {
  name: '${namespace.name}/${subscription.topic}/${subscription.name}'
  properties: subscription.properties
  dependsOn: [topics]
}]

// Declaring the rule '$Default' replaces the catch-all filter ARM gives a new subscription.
resource rules 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2024-01-01' = [for subscription in topology.subscriptions: {
  name: '${namespace.name}/${subscription.topic}/${subscription.name}/${subscription.rule.name}'
  properties: subscription.rule.properties
  dependsOn: [subscriptions]
}]

resource roles 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for role in [dataSender, dataReceiver]: {
  scope: namespace
  name: guid(namespace.id, appPrincipalId, role)
  properties: {
    principalId: appPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', role)
  }
}]

@description('Moderato:Messaging:AzureServiceBus:FullyQualifiedNamespace of the app.')
output fullyQualifiedNamespace string = '${namespace.name}.servicebus.windows.net'

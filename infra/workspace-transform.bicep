// The Functions host records the query string of every request in the url.query property, before any code of the app
// runs. Some links carry an email address there. This rule removes it when the data is ingested, before it is stored.
//
// Not deployed by the pipelines. A workspace accepts a single default rule: check that it has none first.
//
//   az deployment group create -g <workspace resource group> -f workspace-transform.bicep -p workspaceName=<name>
//   az monitor log-analytics workspace update -g <workspace resource group> -n <name> --data-collection-rule <rule id>

@description('Log Analytics workspace of the Application Insights component.')
param workspaceName string

@description('Region of the workspace: the rule must be in the same one.')
param location string = resourceGroup().location

@description('Cloud role name of the support function app.')
param supportRoleName string = 'frostalertsupport'

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: workspaceName
}

resource rule 'Microsoft.Insights/dataCollectionRules@2023-03-11' = {
  name: 'transforms-${uniqueString(workspace.id)}'
  location: location
  kind: 'WorkspaceTransforms'
  properties: {
    destinations: {
      logAnalytics: [
        {
          name: 'workspace'
          workspaceResourceId: workspace.id
        }
      ]
    }
    dataFlows: [
      {
        streams: ['Microsoft-Table-AppRequests']
        destinations: ['workspace']
        transformKql: 'source | extend Properties = iif(AppRoleName == \'${supportRoleName}\', bag_remove_keys(Properties, parse_json(\'["url.query"]\')), Properties)'
      }
    ]
  }
}

output ruleId string = rule.id

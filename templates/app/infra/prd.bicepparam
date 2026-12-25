using './main.bicep'

param environment = 'prd'
param planSku = 'P1v3'
// Set in the pipeline or your shell: the Entra group that administers the SQL server.
param sqlAdminObjectId = readEnvironmentVariable('SQL_ADMIN_OBJECT_ID', '00000000-0000-0000-0000-000000000000')
param sqlAdminName = readEnvironmentVariable('SQL_ADMIN_NAME', 'sql-admins')

|Scenario|Shape|User|n|p50 ms|p95 ms|logical reads|plan (operator: index)|
|-|-|-|-|-|-|-|-|
|1 check|cold: one query (unit + EXISTS)|few, inherited via workspace|300|7.11|26.45|5|Clustered Index Seek: PK_Units; Index Seek: IX_RoleAssignments_User; Nested Loops|
|1 check|per-request cache: load assignments (once per request)|few, inherited via workspace|300|7.46|28.26|3|Index Seek: IX_RoleAssignments_User|
|1 check|per-request cache: each further check (in memory)|few, inherited via workspace|1|0.0037|0.0037|-|-|
|1 check|cold: one query (unit + EXISTS)|many, not assigned (scans 500)|300|9.92|32.01|12|Clustered Index Seek: PK_Units; Index Seek: IX_RoleAssignments_User; Nested Loops|
|1 check|per-request cache: load assignments (once per request)|many, not assigned (scans 500)|300|8.68|30.01|10|Index Seek: IX_RoleAssignments_User|
|1 check|per-request cache: each further check (in memory)|many, not assigned (scans 500)|1|0.0641|0.0641|-|-|
|1 check|cold: one query (unit + EXISTS)|tenant-wide|300|7.24|29.46|5|Clustered Index Seek: PK_Units; Index Seek: IX_RoleAssignments_User; Nested Loops|
|1 check|per-request cache: load assignments (once per request)|tenant-wide|300|1.83|27.41|3|Index Seek: IX_RoleAssignments_User|
|1 check|per-request cache: each further check (in memory)|tenant-wide|1|0.0000|0.0000|-|-|
|2 menu|cold: EXISTS any level|one (1 project)|300|1.63|18.40|3|Index Seek: IX_RoleAssignments_User; Nested Loops|
|2 menu|cold: EXISTS any level|few (3 proj + 1 ws)|300|3.03|17.81|3|Index Seek: IX_RoleAssignments_User; Nested Loops|
|2 menu|cold: EXISTS any level|many (500 proj)|300|2.35|29.14|3|Index Seek: IX_RoleAssignments_User; Nested Loops|
|2 menu|cold: EXISTS any level|tenant-wide|300|2.31|19.75|3|Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list page 50|D|one (1 project)|3|9812.63|10233.58|2227036|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D|one (1 project)|20|1910.73|2068.05|23524|Clustered Index Scan: PK_Items; Index Seek: IX_RoleAssignments_User; Stream Aggregate; Nested Loops|
|3 list page 50|D4|one (1 project)|3|23216.29|24916.50|5461132|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D4|one (1 project)|217|43.27|89.17|52|Index Seek: IX_Items_Tenant_Created; Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Organization_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops|
|3 list page 50|C|one (1 project)|300|9.89|36.28|308|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Sort; Nested Loops|
|3 list count|C|one (1 project)|300|1.81|26.32|8|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Stream Aggregate; Nested Loops|
|3 list page 50|IN-levels|one (1 project)|300|10.43|39.53|163|Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|IN-levels|one (1 project)|300|8.87|28.99|5|Index Seek: IX_Items_Project_Created; Stream Aggregate|
|3 list page 50|IN-flat|one (1 project)|300|11.08|40.92|163|Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|IN-flat|one (1 project)|300|9.84|36.36|5|Index Seek: IX_Items_Project_Created; Stream Aggregate|
|3 list page 50|Hybrid(D)|one (1 project)|3|10064.63|10204.00|2227036|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|Hybrid(D)|one (1 project)|20|1542.90|1789.05|23578|Clustered Index Scan: PK_Items; Index Seek: IX_RoleAssignments_User; Stream Aggregate; Nested Loops|
|3 list page 50|D-sub|one (1 project)|3|11201.00|12291.53|4382950|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D-sub|one (1 project)|300|12.50|38.76|13|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-sub nogoal|one (1 project)|287|29.12|76.37|313|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Sort; Nested Loops; Hash Match|
|3 list count|D-sub nogoal|one (1 project)|300|17.74|39.55|13|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-union|one (1 project)|300|19.96|59.63|335|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Tenant_Created; Merge Join; Sort; Nested Loops; Stream Aggregate|
|3 list count|D-union|one (1 project)|278|30.52|67.49|322|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Hash Match; Nested Loops|
|3 list page 50|D|few (3 proj + 1 ws)|20|418.74|960.77|114262|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D|few (3 proj + 1 ws)|3|4708.58|4941.83|1223430|Clustered Index Scan: PK_Items; Index Seek: IX_RoleAssignments_User; Stream Aggregate; Nested Loops|
|3 list page 50|D4|few (3 proj + 1 ws)|20|1430.05|1689.03|280036|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D4|few (3 proj + 1 ws)|196|48.27|87.39|84|Index Seek: IX_Items_Tenant_Created; Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Organization_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops|
|3 list page 50|C|few (3 proj + 1 ws)|177|51.05|100.17|5884|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Sort; Nested Loops|
|3 list count|C|few (3 proj + 1 ws)|300|8.63|21.04|88|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Stream Aggregate; Nested Loops|
|3 list page 50|IN-levels|few (3 proj + 1 ws)|160|58.99|100.93|5807|Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Clustered Index Seek: PK_Items; Sort; Nested Loops|
|3 list count|IN-levels|few (3 proj + 1 ws)|300|18.23|49.16|38|Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Stream Aggregate; Sort|
|3 list page 50|IN-flat|few (3 proj + 1 ws)|31|317.84|400.10|58960|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|IN-flat|few (3 proj + 1 ws)|300|11.73|41.00|96|Index Seek: IX_Items_Project_Created; Stream Aggregate; Nested Loops; Sort|
|3 list page 50|Hybrid(D)|few (3 proj + 1 ws)|20|710.05|850.53|114262|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|Hybrid(D)|few (3 proj + 1 ws)|3|6464.03|6493.32|1223401|Clustered Index Scan: PK_Items; Index Seek: IX_RoleAssignments_User; Stream Aggregate; Nested Loops|
|3 list page 50|D-sub|few (3 proj + 1 ws)|25|393.13|443.05|224584|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D-sub|few (3 proj + 1 ws)|300|6.76|10.58|45|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-sub nogoal|few (3 proj + 1 ws)|300|28.85|37.46|5892|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Sort; Nested Loops; Hash Match|
|3 list count|D-sub nogoal|few (3 proj + 1 ws)|300|7.01|10.33|45|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-union|few (3 proj + 1 ws)|96|101.99|125.86|59951|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Tenant_Created; Merge Join; Sort; Nested Loops; Stream Aggregate|
|3 list count|D-union|few (3 proj + 1 ws)|300|23.76|33.64|5874|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Hash Match; Nested Loops|
|3 list page 50|D|many (500 proj)|44|227.96|276.97|6433|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D|many (500 proj)|1|timeout (> 60 s)|-|-|-|
|3 list page 50|D4|many (500 proj)|20|943.76|1491.56|21314|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D4|many (500 proj)|45|217.64|316.41|2409|Index Seek: IX_Items_Tenant_Created; Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Organization_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops|
|3 list page 50|C|many (500 proj)|20|969.93|1700.04|161830|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Sort; Nested Loops|
|3 list count|C|many (500 proj)|117|80.15|139.11|2335|Clustered Index Seek: PK_VisibleProjects; Index Seek: IX_Items_Project_Created; Stream Aggregate; Nested Loops|
|3 list page 50|IN-levels|many (500 proj)|108|88.44|158.57|1604|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|IN-levels|many (500 proj)|61|157.01|247.97|2676|Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops; Sort|
|3 list page 50|IN-flat|many (500 proj)|103|99.07|139.61|1604|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|IN-flat|many (500 proj)|67|146.75|227.68|2676|Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops; Sort|
|3 list page 50|Hybrid(D)|many (500 proj)|20|700.28|780.45|6434|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|Hybrid(D)|many (500 proj)|1|timeout (> 60 s)|-|-|-|
|3 list page 50|D-sub|many (500 proj)|20|651.65|850.36|15854|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D-sub|many (500 proj)|38|223.76|457.87|2356|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-sub nogoal|many (500 proj)|20|1430.14|1581.41|161860|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Sort; Nested Loops; Hash Match|
|3 list count|D-sub nogoal|many (500 proj)|41|230.29|348.74|2356|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Organization_Created; Hash Match; Stream Aggregate; Sort|
|3 list page 50|D-union|many (500 proj)|3|1111.60|3970.19|162075|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Tenant_Created; Merge Join; Sort; Nested Loops; Stream Aggregate|
|3 list count|D-union|many (500 proj)|20|1129.25|1300.54|161868|Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Project_Created; Clustered Index Seek: PK_Items; Index Seek: IX_Items_Workspace_Created; Clustered Index Scan: PK_Items; Hash Match; Nested Loops|
|3 list page 50|D|tenant-wide|300|7.85|20.17|313|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D|tenant-wide|20|1347.38|2198.34|23570|Clustered Index Scan: PK_Items; Index Seek: IX_RoleAssignments_User; Stream Aggregate; Nested Loops|
|3 list page 50|D4|tenant-wide|300|1.58|7.89|313|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Index Seek: IX_RoleAssignments_User; Nested Loops|
|3 list count|D4|tenant-wide|20|798.44|931.03|6342|Index Seek: IX_Items_Tenant_Created; Index Seek: IX_RoleAssignments_User; Index Seek: IX_Items_Organization_Created; Index Seek: IX_Items_Workspace_Created; Index Seek: IX_Items_Project_Created; Hash Match; Nested Loops|
|3 list page 50|Hybrid(D)|tenant-wide|300|1.82|8.69|163|Index Seek: IX_Items_Tenant_Created; Clustered Index Seek: PK_Items; Nested Loops|
|3 list count|Hybrid(D)|tenant-wide|43|202.54|388.25|-|-|
|3 list page 50|D, plan compiled for user 'one'|few (3 proj + 1 ws)|24|359.69|622.30|-|-|
|3 list page 50|D, plan compiled for user 'one'|many (500 proj)|20|590.11|687.33|-|-|
|3 list page 50|D, plan compiled for user 'one'|tenant-wide|300|1.24|7.46|-|-|

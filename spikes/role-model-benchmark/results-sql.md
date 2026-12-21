### D: one EXISTS on assignments, stamped ancestor keys
```sql
DECLARE @p int = 50;
DECLARE @u uniqueIdentifier = '00000000-0000-0000-0000-000000000002';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND EXISTS (
    SELECT 1
    FROM [RoleAssignments] AS [r]
    WHERE [r].[UserId] = @u AND [r].[TenantId] = 't-big' AND (([r].[ProjectId] = [i].[ProjectId] AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator', 'Teacher', 'Viewer')) OR ([r].[ProjectId] IS NULL AND [r].[WorkspaceId] = [i].[WorkspaceId] AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')) OR ([r].[WorkspaceId] IS NULL AND [r].[OrganizationId] = [i].[OrganizationId] AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')) OR ([r].[OrganizationId] IS NULL AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator'))))
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### D4: one EXISTS per scope level (role-model.md sketch)
```sql
DECLARE @p int = 50;
DECLARE @u uniqueIdentifier = '00000000-0000-0000-0000-000000000002';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND (EXISTS (
    SELECT 1
    FROM [RoleAssignments] AS [r]
    WHERE [r].[UserId] = @u AND [r].[TenantId] = 't-big' AND [r].[OrganizationId] IS NULL AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')) OR EXISTS (
    SELECT 1
    FROM [RoleAssignments] AS [r0]
    WHERE [r0].[UserId] = @u AND [r0].[TenantId] = 't-big' AND [r0].[WorkspaceId] IS NULL AND [r0].[OrganizationId] = [i].[OrganizationId] AND [r0].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')) OR EXISTS (
    SELECT 1
    FROM [RoleAssignments] AS [r1]
    WHERE [r1].[UserId] = @u AND [r1].[TenantId] = 't-big' AND [r1].[ProjectId] IS NULL AND [r1].[WorkspaceId] = [i].[WorkspaceId] AND [r1].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')) OR EXISTS (
    SELECT 1
    FROM [RoleAssignments] AS [r2]
    WHERE [r2].[UserId] = @u AND [r2].[TenantId] = 't-big' AND [r2].[ProjectId] = [i].[ProjectId] AND [r2].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator', 'Teacher', 'Viewer')))
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### C: EXISTS on precomputed VisibleProjects
```sql
DECLARE @p int = 50;
DECLARE @u uniqueIdentifier = '00000000-0000-0000-0000-000000000002';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND EXISTS (
    SELECT 1
    FROM [VisibleProjects] AS [v]
    WHERE [v].[UserId] = @u AND [v].[TenantId] = 't-big' AND [v].[ProjectId] = [i].[ProjectId])
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### IN-levels: per-level id lists from the request's assignments
```sql
DECLARE @p int = 50;
DECLARE @acc_Projects1 uniqueIdentifier = '01a297e2-c464-7010-aee2-75b867576dd6';
DECLARE @acc_Projects2 uniqueIdentifier = '01a297e2-c483-7416-bd17-935591e83c21';
DECLARE @acc_Projects3 uniqueIdentifier = '01a297e2-c466-750d-97a6-55fbeaeda836';
DECLARE @acc_Workspaces1 uniqueIdentifier = '01a297e2-c464-7b96-afc9-7f08af2c261e';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND ([i].[ProjectId] IN (@acc_Projects1, @acc_Projects2, @acc_Projects3) OR [i].[WorkspaceId] = @acc_Workspaces1)
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### IN-flat: expanded project id list
```sql
DECLARE @p int = 50;
DECLARE @projectIds1 uniqueIdentifier = '01a297e2-c464-7010-aee2-75b867576dd6';
DECLARE @projectIds2 uniqueIdentifier = '01a297e2-c483-7416-bd17-935591e83c21';
DECLARE @projectIds3 uniqueIdentifier = '01a297e2-c466-750d-97a6-55fbeaeda836';
DECLARE @projectIds4 uniqueIdentifier = '01a297e2-c464-77f1-a927-0b7e4340522a';
DECLARE @projectIds5 uniqueIdentifier = '01a297e2-c464-7938-aa47-10d1040f7f96';
DECLARE @projectIds6 uniqueIdentifier = '01a297e2-c464-78e9-826e-14cabd8652c5';
DECLARE @projectIds7 uniqueIdentifier = '01a297e2-c464-7bbd-8b16-28ea39fa93b1';
DECLARE @projectIds8 uniqueIdentifier = '01a297e2-c464-76e3-a3de-3b7d29619302';
DECLARE @projectIds9 uniqueIdentifier = '01a297e2-c464-734f-aae4-4bdf32ada655';
DECLARE @projectIds10 uniqueIdentifier = '01a297e2-c464-7c36-9b8d-4bf29b8a4cf1';
DECLARE @projectIds11 uniqueIdentifier = '01a297e2-c464-7594-b63a-5855e1a987a0';
DECLARE @projectIds12 uniqueIdentifier = '01a297e2-c464-7ae6-8d23-69aab35aa0a1';
DECLARE @projectIds13 uniqueIdentifier = '01a297e2-c464-7e09-9372-7275266d9e7a';
DECLARE @projectIds14 uniqueIdentifier = '01a297e2-c464-7ef0-b463-8a97079687a5';
DECLARE @projectIds15 uniqueIdentifier = '01a297e2-c464-7ce8-8c82-907f215a3116';
DECLARE @projectIds16 uniqueIdentifier = '01a297e2-c464-7a5d-a314-b229a5964ddf';
DECLARE @projectIds17 uniqueIdentifier = '01a297e2-c464-7ebb-b51f-d496a86f2eea';
DECLARE @projectIds18 uniqueIdentifier = '01a297e2-c464-7e6f-ac8e-fdc041c10289';
DECLARE @projectIds19 uniqueIdentifier = '01a297e2-c464-7e6f-ac8e-fdc041c10289';
DECLARE @projectIds20 uniqueIdentifier = '01a297e2-c464-7e6f-ac8e-fdc041c10289';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND [i].[ProjectId] IN (@projectIds1, @projectIds2, @projectIds3, @projectIds4, @projectIds5, @projectIds6, @projectIds7, @projectIds8, @projectIds9, @projectIds10, @projectIds11, @projectIds12, @projectIds13, @projectIds14, @projectIds15, @projectIds16, @projectIds17, @projectIds18, @projectIds19, @projectIds20)
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### Hybrid tenant-wide: tenant filter only
```sql
DECLARE @p int = 50;

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big'
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### D-sub: per-level IN (subquery) on assignments (behind the hybrid skip)
```sql
DECLARE @p int = 50;
DECLARE @u uniqueIdentifier = '00000000-0000-0000-0000-000000000002';

SELECT TOP(@p) [i].[Id], [i].[Title], [i].[CreatedAt], [i].[ProjectId]
FROM [Items] AS [i]
WHERE [i].[TenantId] = 't-big' AND ([i].[ProjectId] IN (
    SELECT [r].[ProjectId]
    FROM [RoleAssignments] AS [r]
    WHERE [r].[UserId] = @u AND [r].[TenantId] = 't-big' AND [r].[ProjectId] IS NOT NULL AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator', 'Teacher', 'Viewer')
) OR [i].[WorkspaceId] IN (
    SELECT [r0].[WorkspaceId]
    FROM [RoleAssignments] AS [r0]
    WHERE [r0].[UserId] = @u AND [r0].[TenantId] = 't-big' AND [r0].[ProjectId] IS NULL AND [r0].[WorkspaceId] IS NOT NULL AND [r0].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')
) OR [i].[OrganizationId] IN (
    SELECT [r1].[OrganizationId]
    FROM [RoleAssignments] AS [r1]
    WHERE [r1].[UserId] = @u AND [r1].[TenantId] = 't-big' AND [r1].[WorkspaceId] IS NULL AND [r1].[OrganizationId] IS NOT NULL AND [r1].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator')
))
ORDER BY [i].[CreatedAt] DESC, [i].[Id] DESC
```

### D-union: one EXISTS branch per level, UNION (behind the hybrid skip)
```sql
DECLARE @p int = 50;
DECLARE @u uniqueIdentifier = '00000000-0000-0000-0000-000000000002';

SELECT TOP(@p) [u0].[Id], [u0].[Title], [u0].[CreatedAt], [u0].[ProjectId]
FROM (
    SELECT [i].[Id], [i].[CreatedAt], [i].[OrganizationId], [i].[ProjectId], [i].[TenantId], [i].[Title], [i].[WorkspaceId]
    FROM [Items] AS [i]
    WHERE [i].[TenantId] = 't-big' AND EXISTS (
        SELECT 1
        FROM [RoleAssignments] AS [r]
        WHERE [r].[UserId] = @u AND [r].[TenantId] = 't-big' AND [r].[ProjectId] = [i].[ProjectId] AND [r].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator', 'Teacher', 'Viewer'))
    UNION
    SELECT [i0].[Id], [i0].[CreatedAt], [i0].[OrganizationId], [i0].[ProjectId], [i0].[TenantId], [i0].[Title], [i0].[WorkspaceId]
    FROM [Items] AS [i0]
    WHERE [i0].[TenantId] = 't-big' AND EXISTS (
        SELECT 1
        FROM [RoleAssignments] AS [r0]
        WHERE [r0].[UserId] = @u AND [r0].[TenantId] = 't-big' AND [r0].[ProjectId] IS NULL AND [r0].[WorkspaceId] = [i0].[WorkspaceId] AND [r0].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator'))
    UNION
    SELECT [i1].[Id], [i1].[CreatedAt], [i1].[OrganizationId], [i1].[ProjectId], [i1].[TenantId], [i1].[Title], [i1].[WorkspaceId]
    FROM [Items] AS [i1]
    WHERE [i1].[TenantId] = 't-big' AND EXISTS (
        SELECT 1
        FROM [RoleAssignments] AS [r1]
        WHERE [r1].[UserId] = @u AND [r1].[TenantId] = 't-big' AND [r1].[WorkspaceId] IS NULL AND [r1].[OrganizationId] = [i1].[OrganizationId] AND [r1].[Role] IN ('TenantAdmin', 'OrgManager', 'Coordinator'))
) AS [u0]
ORDER BY [u0].[CreatedAt] DESC, [u0].[Id] DESC
```


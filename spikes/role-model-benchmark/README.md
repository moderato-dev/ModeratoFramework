# Role-model benchmark spike (#220)

Throwaway, kept for reproducibility; not in `Moderato.slnx`. Results and verdict: Studio `plan/refinement/research/role-model-benchmark.md`.

Data (seeded, `Random(220)`): 5 tenants (one big), Organization → Workspace → Project, 9.8k units, 100k users, 500k role assignments, 1M project-owned items with stamped ancestor keys, 2.5M precomputed visible-project rows (shape C).

```bash
# one SQL Server container; the SA password only in an env var
docker run -d --name spike220-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD -e MSSQL_MEMORY_LIMIT_MB=2560 --memory 3g -p 14330:1433 mcr.microsoft.com/mssql/server:2022-latest
export SPIKE_SQL="Server=localhost,14330;Database=RoleBench;User Id=sa;Password=$MSSQL_SA_PASSWORD;TrustServerCertificate=true;Command Timeout=60"
dotnet run -c Release                     # seeds once (~8 min), then all scenarios; --reseed rebuilds the data
dotnet run -c Release -- --only=D-sub,C   # list scenarios for some shapes only (results-extra.md)
```

Output: `results.md` (p50/p95, logical reads, plan operators per scenario), `results-sql.md` (SQL EF Core generates per shape).

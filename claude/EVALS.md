# Skill evaluations

Run each prompt in a Moderato sample project, once with and once without the plugins; compare. Extend when a skill changes.

|Skill|Prompt|Expect|
|-|-|-|
|dotnet-backend|"Add an endpoint to close an account."|`Result` + `union`, every error mapped, `RequireAuthorization`, `.Audited`, `CancellationToken`, no `IQueryable`|
|dotnet-backend|"List all customers."|`PagedResult`, default 25/max 100, stable sort, QUERY or GET with paging|
|dotnet-backend|"Call the accounting API to send invoice lines."|Domain port + adapter project, resilience handler, functional 404 → result|
|dotnet-testing|"Implement: a blocked customer cannot open an account."|Failing test first, builder `AsBlockedCustomer()`, behavioural name, xUnit `Assert`|
|new-feature|`/moderato-dotnet:new-feature Banking CloseAccount`|Runs `dotnet new moderato-feature` or says the template is missing; completes the checklist|
|react-frontend|"Show the customers in a table with a search box."|Feature hook on query keys, filters/page in URL, UI contract components, translated texts|
|frontend-testing|"Write an e2e test for opening an account."|POM → actions → flow, `getByTestId`|
|azure-bicep|"Add a Key Vault for tst."|CAF name with env postfix, AVM module, managed identity, no secrets|
|security|"Return the account by id."|Object-level + tenant check, 404 for other tenant|
|localization|"Add an error message for a closed account."|Error record = key, ICU in base file, all languages|
|review|`/moderato-engineering:review`|Findings in the fixed format, whitelist table, verdict|
|framework-feedback|"Reviewer: you forgot paging again."|Classified as framework rule, proposes a convention test before skill text|

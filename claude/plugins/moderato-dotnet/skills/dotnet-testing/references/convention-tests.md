# Convention tests

Analyzers first (`Moderato.Analyzers`, feedback while typing); the rest via `Moderato.Testing.Architecture` (reflection, no external library).

|Rule|Check|
|-|-|
|Modules reference only other modules' `Application.Contracts`|Assembly references|
|Domain has no infrastructure/ASP.NET Core/EF references|Assembly references|
|Handlers take `CancellationToken`|Reflection (+ CA2016 for forwarding)|
|List endpoints return `PagedResult<T>`|Endpoint metadata|
|Every contract property has an example|Generated OpenAPI|
|Every integration event in AsyncAPI|Types vs spec|
|Every `DomainError`: docs + all translations|Types vs docs and locale files|
|Every aggregate has audit config|`AggregateRoot` types|
|Repositories never return `IQueryable`|Interface signatures|
|Booleans start with `Is`/`Has`/`Can`|Reflection or analyzer|
|Framework versions match|`global.json`, `package.json`, `.claude/settings.json`|

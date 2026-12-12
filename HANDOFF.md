# Handoff en retro: uitbouw van Moderato

Stand op 12 december 2026, branch `feature/framework-build-out` (commit `7c777ed`). Dit document is tijdelijk: het is bedoeld voor de review en mag weg zodra de punten verwerkt zijn.

## 1. Wat er ligt

| Onderdeel | Stand |
|-|-|
| Pakketten `Moderato.*` | Alles gebouwd behalve `Moderato.Functions` |
| Templates | `moderato-app`, `moderato-module`, `moderato-feature` + JS-featuregenerator |
| JS-pakketten | `@moderato/*` in `src/js/packages` |
| Banking-referentie | `tests/Banking`: de gecompileerde bron van de skill-voorbeelden |
| Sample | `samples/Ticketing`: Catalog, Reservations, Payments, nep-PSP, frontend, Playwright-flows |
| Skills | Herschreven op wat gebouwd is; nieuwe `messaging.md`, `jobs.md`, `reliability.md` |
| ADR's | 0017–0033 op Proposed; 3 app-ADR's in de sample |
| Pipelines | `azure-pipelines.yml` (framework en app-template): geschreven, nooit gedraaid |
| Gatenlogboek | `samples/Ticketing/docs/framework-gaps.md`: 48 opgelost, 21 open |

## 2. Wat is gecontroleerd en wat niet

**Door de hoofdsessie zelf gedraaid na de laatste wijzigingen**
- `dotnet build Moderato.slnx` en `Ticketing.slnx`: 0 warnings, 0 errors.
- `node scripts/docs-check.mjs`: geslaagd.
- `Ticketing.ConventionTests` (32) en `Ticketing.FlowTests` (7): groen.

**Alleen door een bouw-agent gemeld, niet herhaald na fase 9**
- Volledige testrun van het framework, inclusief trage tests.
- `template-smoke` (niet meer gelopen na de laatste generatorwijziging en na het toevoegen van de pipeline aan de app-template) en `pack-smoke`.
- pnpm-checks in root en sample; de overige zes testprojecten van Ticketing.
- Playwright-flows; flows op Service Bus-emulator + Hangfire.

**Nooit geprobeerd**
- Uitrol op echt Azure (Bicep, Service Bus-rollen).
- Devcontainer-image van de template bouwen; de harness in Container App Jobs.
- BFF tegen Entra; BFF-login in een echte browser buiten Playwright.
- Hangfire met meerdere processen; `dotnet publish` met frontend.
- De pipeline-YAML.

**Eerste actie na deze handoff:** de eindverificatie draaien met voldoende vrij geheugen (Rider dicht):
`dotnet test --solution Moderato.slnx -p:ModeratoSlowTests=true`, `node scripts/pack-smoke.mjs`, `node scripts/template-smoke.mjs`, `pnpm test && pnpm lint && pnpm typecheck`, en in `samples/Ticketing` elk testproject plus de e2e-flows.

## 3. Retro

### Wat goed werkte
- **De sample als test van de skills.** Agents die alleen de plugin-skills en templates kregen, bouwden drie modules en een frontend. Elke plek waar ze moesten gokken, kwam in het gatenlogboek; dat leverde 69 concrete verbeterpunten op in plaats van vage indrukken.
- **Banking als gecompileerde referentie.** Skill-voorbeelden die uit echte, geteste code komen, bleken betrouwbaar; de verzonnen voorbeelden (`CustomerAccounts`) waren precies de plekken waar agents struikelden.
- **Abstracties met contracttests.** In-process ↔ Service Bus en in-memory ↔ Hangfire wisselen werkte via configuratie; dezelfde zes flows liepen op beide.
- **Unions voor fouten.** Een genegeerde `Result` bouwt niet; agents handelden fouten daardoor volledig af zonder dat het in de opdracht stond.
- **Eén agent tegelijk, kleine gesloten stappen, commit per stap.** Een Windows-herstart en twee geheugenstops kostten daardoor nooit meer dan één stap.
- **Trage tests achter een schakelaar** (`ModeratoSlowTests`) en SQL via `MODERATO_TEST_SQL`: de korte lus bleef snel en werkt zonder Docker.

### Wat niet werkte
- **Geheugen op de ontwikkelmachine.** Met Rider open bleef er te weinig over; achtergrondruns werden driemaal afgebroken. Gevolg: de eindverificatie staat nog open.
- **Skills die fixturecode als framework-API voorstelden.** `api.RelayAsync`, `api.Jobs`, `ReadOutboxAsync` bestonden alleen in Banking. Elke module-agent schreef ze opnieuw. Nu opgelost in `Moderato.Testing.Integration`.
- **Templates die alleen in isolatie klopten.** De module-fixture migreerde alleen de eigen module; bij de tweede module viel de eerste om. Het featuretemplate gaf routes als `/halls/create-hall` en één permissie per use case.
- **Fouten die alleen onder productie-adapters of parallel optreden.** Niet-thread-veilige `RangeAttribute`, excepties bij het stoppen van Hangfire/Service Bus, een relay die eeuwig wachtte op een nepklok. Geen pakkettest ving ze; de sample wel.
- **Build-time OpenAPI botste met opstartvalidatie.** Een verplicht secret brak de build. Nu overgeslagen tijdens generatie (ADR-0030).
- **Standaard-CSP blokkeerde de eigen frontend.** Backend en frontend waren apart getest; pas samen viel het op.
- **Rapporten van agents zijn geen bewijs.** Tweemaal was een "alles groen" achterhaald door een latere wijziging van dezelfde agent. Zelf nadraaien blijft nodig.
- **TDD in de frontend was zwak.** Alleen booking heeft een echte rode run; catalog en backoffice kregen tests en pagina's tegelijk.
- **Azure DevOps-push mislukte.** `softori-development` hangt niet aan een Entra-tenant; `az login` werkt er niet. Tijdelijk gepusht naar een privé-repository op GitHub.

### Lessen voor de werkwijze
- Bouw na elk pakket meteen een kleine consument; wacht niet tot fase 7.
- Laat de sample minstens twee modules en één productie-adapter raken vóór de templates "af" heten.
- Zware verificatie hoort in de pipeline of de devcontainer, niet op een machine waar een IDE draait.

## 4. Beslissingen die op jou wachten

| Onderwerp | Vraag |
|-|-|
| ADR 0017–0033 | Aanvaarden, aanpassen of verwerpen; 0005 (FluentMigrator) staat ook nog op Proposed |
| ADR-0033 | Een host zonder modules is geldig: keert een eerdere, geteste keuze om |
| ADR-0031 | Botsende schemanamen laten de build falen in plaats van automatisch een prefix te krijgen |
| MOD0201 | `Was`/`Had` toelaten voor booleans op event-records? |
| CA1508 | Uitzetten voor union-switches in de SDK-configuratie? |
| Permissies | Grof (`catalog.halls.manage`) of één per use case zoals het template genereert? |
| Vraagprijs en korting | Drempels en "beste korting wint, gelijkspel → groep" (sample-ADR 0001) |
| Mislukte betaling | Order wordt geannuleerd, geen nieuwe poging (sample-ADR 0002) |
| Keycloak-clientsecret | Blijft in `appsettings.Development.json` of naar user secrets? |
| Remote | GitHub is tijdelijk; verhuizen naar Azure DevOps vraagt een PAT |

## 5. Open werk aan framework, templates en skills

### Pakketten en analyzers
- Analyzers of conventietests voor regels die nu alleen in de skills staan: één `SaveChanges` per use case, `.Audited` op schrijvende endpoints, `RequireIdempotencyKey` op creaties, idempotente handlers.
- AsyncAPI-generator; `EveryAggregateHasAuditConfiguration` bruikbaar maken.
- BFF: sessie-opslag, door de IdP gestart afmelden, vertalingen van de twee foutcodes, foutafhandeling op de callback.
- SDK: XML-docs van NuGet-pakketten naar de output kopiëren (template heeft een workaround); pins van derden niet in elke app kopiëren.
- Bundels: `Layer`-pakket voor `.Module` en voor `Domain.Shared`.
- OpenAPI: neutraal voorbeeld voor `ProblemDetails.type` (nu een Banking-code).
- Testhulp: gedeelde `SendAsync(method, route, body)`-helper zodat CA1054/CA2000/CA1812 niet in elke app terugkomen.
- `@moderato/ui-contracts`: toggle-knop, datum-tijdveld, bedragnotatie; ICU-subset zonder valutastijl.
- `moderato-i18n validate`: dynamische sleutels niet als ongebruikt melden.

### Templates
- `moderato-feature`: varianten voor lezen van één resource (GET + HEAD + ETag) en `QUERY`-lookup; geen domeintest voor queries; permissies volgens de beslissing hierboven.
- Tenantnamen op één plek in plaats van in `appsettings.json` én fixture.
- Playwright-scaffold genereren (nu alleen beschreven in de skill).
- Placeholder-OpenAPI per feature vervangen door het hostdocument.

### Skills
- `new-feature`: feature op een bestaand aggregate; use case die één aggregate wijzigt en een ander aanmaakt.
- `results-and-errors.md`: unions en `?:` met `null` (CS8604).
- `jobs.md`: een `PerTenant`-job is één definitie die bij uitvoering uitwaaiert.
- Namespaces van de pakketten vindbaar maken.
- Frontend-TDD: de volgorde "test rood, dan pagina" afdwingbaar beschrijven.

### Sample
- Geen databaseconstraint op overlap in Catalog; dubbele kortingscode geeft 500 in plaats van 409.
- `FindPerformances` zonder statusfilter; `OrderListItem` zonder titel van de voorstelling.
- Nep-PSP zonder terugkeer-URL; geen eigen tests voor `tools/FakePsp`.
- Zaal met één zone in de UI; kortingscode niet per voorstelling te beperken.

## 6. Handout voor een AI die hieraan verder werkt

**Lees eerst:** `CLAUDE.md`, `docs/README.md`, `docs/adr/README.md`, `src/README.md`, dit document, en `samples/Ticketing/docs/framework-gaps.md`. Laad de plugins: `claude --plugin-dir ./claude/plugins`.

**Vaste regels**
- TDD: eerst een falende test; klasse- en testnamen lezen als specificatie.
- Een conventiewijziging raakt vier plekken: skill-referentie, checklist, voorbeeld (Banking), analyzer of conventietest.
- Eén thuis per feit in de docs; `node scripts/docs-check.mjs` vóór elke commit.
- Conventional Commits; een ADR per frameworkbeslissing; versie alleen via `version.json` + `sync-version.mjs`.
- Geen directe afhankelijkheid op Service Bus, Hangfire of Polly buiten de adapterpakketten.
- Elke app heeft een devcontainer zonder Docker-in-Docker; geen Aspire.

**Werkwijze die hier werkte**
- Eén stap = één pakket of één gat; commit na elke groene stap.
- Testprojecten één voor één: `dotnet test --project tests/<Naam>`; trage tests met `-p:ModeratoSlowTests=true`. Lange uitvoer naar een logbestand en daarin zoeken.
- Na een pakketwijziging die de sample of templates raakt: `node scripts/pack-local.mjs`, dan `~/.nuget/packages/moderato.*` leegmaken en `dotnet restore --force-evaluate` in de sample.
- Templatewijziging: `node scripts/template-smoke.mjs`. Pakketwijziging: `node scripts/pack-smoke.mjs`.
- Wijzig in de sample niets wat een gat in framework of skill verbergt: los het gat op en markeer het in het gatenlogboek.
- Meld wat niet gedraaid is als "niet gedraaid"; neem cijfers uit een eerder rapport niet over als ze van vóór een wijziging dateren.

**Valkuilen op deze machine**
- Poort 1433 is bezet door een container `sqlserver` die niet van dit project is; de sample gebruikt `SQL_PORT=14333`.
- `timeout` stopt op Windows geen procesboom; lange builds in de achtergrond draaien met uitvoer naar een bestand.
- Host draait Node 23, buiten `engines`; de devcontainer is de referentie.

**Volgorde voor het resterende werk**
1. Eindverificatie (sectie 2) en wat daaruit rood komt.
2. Beslissingen uit sectie 4 verwerken in ADR-status, analyzers en templates.
3. Open werk uit sectie 5, elk punt test-first en met de vier plekken van een conventiewijziging.
4. Pipeline één keer echt draaien; devcontainer-image bouwen; daarna de punten uit "nooit geprobeerd".

## 7. De demo starten

Zie `samples/Ticketing/README.md` ("local run"). Kort: compose met profiel `keycloak` en `SQL_PORT=14333`, database `ticketing`, `migrate`, `seed`, `tools/FakePsp`, frontend bouwen, host starten op `https://localhost:7180`. Gebruikers: `bob` en `carol` (kopers), `alice` (backoffice); wachtwoord gelijk aan de naam.

import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { citedAdrs, citedDiagnosticIds, definedDiagnosticIds, conventionChecks, declaredErrors, definedMembers, flatErrors, oneLineMatches } from '../lib/references.mjs';

describe('citedAdrs', () => {
  test('finds every ADR number cited in a text', () => {
    assert.deepEqual([...citedAdrs('see ADR-0018, also ADR-0002 and ADR-0018 again')].sort(), ['0002', '0018']);
  });
  test('ignores numbers that are not ADR citations', () => {
    assert.deepEqual([...citedAdrs('version 0018, ADR 18, xADR-0001')], []);
  });
});

describe('citedDiagnosticIds', () => {
  test('finds analyzer, generator and suppressor ids', () => {
    assert.deepEqual([...citedDiagnosticIds('MOD0101, `MODL002`, MODID001 and MODS0001')].sort(), ['MOD0101', 'MODID001', 'MODL002', 'MODS0001']);
  });
  test('ignores the all-zero placeholder of templates', () => {
    assert.deepEqual([...citedDiagnosticIds('MOD0000: description of the rule')], []);
  });
  test('reads the shorthand MOD0503/0504 as both ids', () => {
    assert.deepEqual([...citedDiagnosticIds('|MOD0503/0504|')].sort(), ['MOD0503', 'MOD0504']);
  });
});

describe('definedDiagnosticIds', () => {
  test('reads ids defined as string literals in C# source', () => {
    assert.deepEqual([...definedDiagnosticIds('public const string A = "MOD0101"; Create("MODL001", ...)')].sort(), ['MOD0101', 'MODL001']);
  });
});

describe('conventionChecks', () => {
  const table = [
    '|Rule|Check|Also|',
    '|-|-|-|',
    '|Modules|`ModulesReferenceOnlyContracts()`|MOD0502|',
    '|Paged|`ApiConventions.ListEndpointsReturnPagedResult`||',
    '|Versions|`FrameworkConventions.VersionsMatch(root)`|framework repo|',
    '|Audit|`EveryAggregateHasAuditConfiguration`|not in Banking yet|',
  ].join('\n');

  test('names the member each row of the Rule|Check table relies on', () => {
    assert.deepEqual(conventionChecks(table), [
      'ModulesReferenceOnlyContracts',
      'ListEndpointsReturnPagedResult',
      'VersionsMatch',
      'EveryAggregateHasAuditConfiguration',
    ]);
  });
});

describe('definedMembers', () => {
  test('reads public method and property names from C# source', () => {
    const source = 'public static Convention DomainIsPure() => x; public Convention BooleansUseVerbPrefix(params X[] a) {} public static Convention ListEndpointsReturnPagedResult { get; }';
    assert.deepEqual([...definedMembers(source)].sort(), ['BooleansUseVerbPrefix', 'DomainIsPure', 'ListEndpointsReturnPagedResult']);
  });
  test('reads generic methods', () => {
    const source = 'public ModuleConventions DomainErrorsAreTranslated<TKeys>(IReadOnlyDictionary<string, TKeys> keys)';
    assert.deepEqual([...definedMembers(source)], ['DomainErrorsAreTranslated']);
  });
});

describe('flatErrors', () => {
  const framework = declaredErrors('public sealed record StaleVersionError(long A) : ConcurrencyError("x"); public abstract record NotFoundError;');

  test('finds a created, declared or validated error outside an Errors class', () =>
    assert.deepEqual(
      flatErrors('new OrderNotFoundError(id); record SeatTakenError(); private static InvalidEmailError? Validate(string v)', framework),
      ['OrderNotFoundError', 'SeatTakenError', 'InvalidEmailError']));
  test('allows errors of an Errors class, framework errors, unions and type parameters', () =>
    assert.deepEqual(
      flatErrors('new OrderErrors.NotFound(id); new StaleVersionError(1); public union PlaceOrderError(OrderErrors.NotFound); new TError();', framework), []));
});

describe('oneLineMatches', () => {
  test('finds Match with both arguments on one line of fenced code', () =>
    assert.deepEqual(oneLineMatches('```csharp\nr.Match(success: x => x, failure: e => y);\n```'), [2]));
  test('allows one argument per line, and prose', () =>
    assert.deepEqual(oneLineMatches('`r.Match(success: x => x, failure: y)`\n```csharp\nr.Match(\n    success: x => x,\n    failure: y\n);\n```'), []));
});

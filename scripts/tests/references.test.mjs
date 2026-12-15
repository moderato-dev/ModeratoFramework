import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { citedAdrs, citedDiagnosticIds, definedDiagnosticIds, conventionChecks, definedMembers } from '../lib/references.mjs';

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
    const source = 'public static Convention DomainIsPure() => x; public Convention BooleansUseIsHasCanPrefix(params X[] a) {} public static Convention ListEndpointsReturnPagedResult { get; }';
    assert.deepEqual([...definedMembers(source)].sort(), ['BooleansUseIsHasCanPrefix', 'DomainIsPure', 'ListEndpointsReturnPagedResult']);
  });
  test('reads generic methods', () => {
    const source = 'public ModuleConventions DomainErrorsAreTranslated<TKeys>(IReadOnlyDictionary<string, TKeys> keys)';
    assert.deepEqual([...definedMembers(source)], ['DomainErrorsAreTranslated']);
  });
});

import test from 'node:test';
import assert from 'node:assert/strict';
import {
  activeFilterCount,
  buildChangeInspector,
  buildGroupInspector,
  canonicalSignatureFromEntityPath,
  copyText,
  createOwnerGroups,
  formatOwnerSummary,
  humanizeLabel,
  indexReportChanges,
  isOwnerExpanded,
  matchesFilters,
  moveVisibleSelection,
  nextOwnerExpansion,
  normalizeSearchText,
  ownerPath,
  parseReportState,
  reconcileSelection,
  serializeReportState,
  shortEntityIdentity,
  shouldMaterializeOwnerChildren,
  sortChanges,
  sortGroups,
  sourceDocumentPath,
  stableFragmentId,
  toggleFilterSelection,
  projectOwnerGroups,
} from '../src/RttiDiffAnalyzer.Core/Reporting/Assets/report.mjs';

test('humanizeLabel presents canonical enum values without changing their stored identity', () => {
  assert.equal(humanizeLabel('ReviewRequired'), 'Review required');
  assert.equal(humanizeLabel('GlobalFunction'), 'Global function');
  assert.equal(humanizeLabel('Breaking'), 'Breaking');
  assert.equal(humanizeLabel(''), '');
});

test('shortEntityIdentity keeps a readable leaf while canonical identity remains separate', () => {
  assert.equal(shortEntityIdentity('class:Vehicle/property:speed'), 'speed');
  assert.equal(shortEntityIdentity('class:Vehicle/function:Vehicle::Drive(Float)->Void'),
    'Vehicle::Drive(Float)->Void');
  assert.equal(shortEntityIdentity('class:Vehicle'), 'Vehicle');
  assert.equal(shortEntityIdentity('future:opaque/path'), 'path');
});

test('activeFilterCount counts query and selected factual filters only', () => {
  assert.equal(activeFilterCount({
    query: 'vehicle',
    severities: ['Breaking'],
    categories: ['Property', 'Function'],
    changeKinds: [],
    confidences: ['High'],
    domains: ['Vehicle'],
    view: 'flat',
    sort: 'entityPath',
  }), 6);
  assert.equal(activeFilterCount({ query: '   ' }), 0);
});

test('moveVisibleSelection navigates ordered visible changes without losing report state', () => {
  const visible = [
    change('class:Vehicle/property:a', 'Property', { id: 'a' }),
    change('class:Vehicle/property:b', 'Property', { id: 'b' }),
    change('class:Vehicle/property:c', 'Property', { id: 'c' }),
  ];
  const state = { query: 'vehicle', view: 'grouped', sort: 'severity', selection: { kind: 'change', value: 'b' } };

  assert.deepEqual(moveVisibleSelection(state, visible, 1),
    { ...state, selection: { kind: 'change', value: 'c' } });
  assert.deepEqual(moveVisibleSelection(state, visible, -1),
    { ...state, selection: { kind: 'change', value: 'a' } });
  assert.deepEqual(moveVisibleSelection({ ...state, selection: null }, visible, 1),
    { ...state, selection: { kind: 'change', value: 'a' } });
  assert.deepEqual(moveVisibleSelection(state, [], 1), { ...state, selection: null });
});

function change(entityPath, entityKind, overrides = {}) {
  return {
    id: overrides.id ?? `id-${entityPath}`,
    entityPath,
    entityKind,
    changeKind: overrides.changeKind ?? 'Modified',
    severity: overrides.severity ?? 'ReviewRequired',
    confidence: overrides.confidence ?? 'Medium',
    ruleCode: overrides.ruleCode ?? 'RULE',
    rationale: overrides.rationale ?? 'Reason',
    deltas: overrides.deltas ?? [],
    relatedCandidates: overrides.relatedCandidates ?? [],
    domains: overrides.domains ?? [],
  };
}

test('normalizeSearchText indexes the searchable change fields', () => {
  const value = normalizeSearchText({
    entityPath: 'class:Needle',
    ruleCode: 'RULE_CODE',
    rationale: 'Reason',
    deltas: [{ field: 'type', oldValue: 'Int32', newValue: 'Float' }],
    relatedCandidates: ['Candidate'],
  });

  assert.equal(value, 'class:needle rule_code reason type int32 float candidate');
});

test('matchesFilters combines query severity category change kind and confidence on ten thousand changes', () => {
  const changes = Array.from({ length: 10_000 }, (_, index) => ({
    entityPath: index % 100 === 0 ? `class:Needle${index}` : `class:Other${index}`,
    entityKind: index % 2 === 0 ? 'Function' : 'Property',
    changeKind: index % 4 === 0 ? 'Modified' : 'Added',
    severity: index % 5 === 0 ? 'Breaking' : 'Compatible',
    confidence: index % 10 === 0 ? 'High' : 'Medium',
    ruleCode: 'RULE',
    rationale: 'reason',
    deltas: [],
    relatedCandidates: [],
  }));

  const result = changes.filter(change => matchesFilters(
    change,
    'needle',
    new Set(['Breaking']),
    new Set(['Function']),
    new Set(['Modified']),
    new Set(['High'])));

  assert.equal(result.length, 100);
});

test('matchesFilters includes factual domain annotations without replacing entity categories', () => {
  const annotated = change('class:Player/property:health', 'Property', {
    domains: [{ domainId: 'Player', confidence: 'High' }],
  });

  assert.equal(matchesFilters(annotated, '', new Set(), new Set(['Property']), new Set(), new Set(), new Set(['Player'])), true);
  assert.equal(matchesFilters(annotated, '', new Set(), new Set(['Property']), new Set(), new Set(), new Set(['Vehicles'])), false);
});

test('domain filters survive deep-link serialization and restoration', () => {
  const changes = [change('class:Player', 'Class', {
    id: 'player',
    domains: [{ domainId: 'Player', confidence: 'High' }],
  })];
  const groups = createOwnerGroups(changes, changes);
  const fragment = serializeReportState({ domains: ['Player'], view: 'grouped', sort: 'severity' });
  const restored = parseReportState(fragment, changes, groups);

  assert.deepEqual(restored.domains, ['Player']);
});

test('toggleFilterSelection activates and deactivates the same filter with one click', () => {
  const activated = toggleFilterSelection(new Set(), 'Breaking');
  assert.deepEqual([...activated], ['Breaking']);

  const deactivated = toggleFilterSelection(activated, 'Breaking');
  assert.deepEqual([...deactivated], []);
});

test('ownerPath groups class members under their owning class', () => {
  assert.equal(ownerPath(change('class:Vehicle/property:speed', 'Property')), 'class:Vehicle');
  assert.equal(ownerPath(change('class:Vehicle/function:Vehicle::Drive(Float)->Void', 'Function')), 'class:Vehicle');
  assert.equal(ownerPath(change('class:Vehicle', 'Class')), 'class:Vehicle');
});

test('ownerPath groups enum and bitfield members under their top level owner', () => {
  assert.equal(ownerPath(change('enum:Mode/member:Fast', 'EnumMember')), 'enum:Mode');
  assert.equal(ownerPath(change('bitfield:Flags/member:Visible', 'BitfieldMember')), 'bitfield:Flags');
});

test('ownerPath keeps each global function as its own owner', () => {
  assert.equal(
    ownerPath(change('global:<global>::Ping()->Void', 'GlobalFunction')),
    'global:<global>::Ping()->Void');
});

test('ownerPath retains malformed and future paths without dropping or merging', () => {
  assert.equal(ownerPath(change('future:opaque/path', 'Class')), 'future:opaque/path');
  assert.equal(ownerPath(change('', 'Property')), '');
  assert.notEqual(
    ownerPath(change('future:opaque/path', 'Class')),
    ownerPath(change('future:opaque/other', 'Class')));
});

test('sourceDocumentPath infers only deterministic RTTI Dumper JSON paths', () => {
  assert.equal(sourceDocumentPath('class:Vehicle'), 'json/classes/Vehicle.json');
  assert.equal(sourceDocumentPath('enum:Mode'), 'json/enums/Mode.json');
  assert.equal(sourceDocumentPath('bitfield:Flags'), 'json/bitfields/Flags.json');
  assert.equal(sourceDocumentPath('global:<global>::Ping()->Void'), 'json/globals.json');
  assert.equal(sourceDocumentPath('future:opaque/path'), null);
});

test('createOwnerGroups distinguishes visible and total counts and retains every change once', () => {
  const changes = [
    change('class:Device/property:load', 'Property', {
      id: 'property',
      severity: 'Breaking',
      confidence: 'Medium',
    }),
    change('class:Device/function:Device::Reset()->Void', 'Function', {
      id: 'function',
      changeKind: 'Removed',
      severity: 'ReviewRequired',
      confidence: 'High',
    }),
    change('enum:Mode/member:Fast', 'EnumMember', {
      id: 'member',
      changeKind: 'Added',
      severity: 'Compatible',
      confidence: 'Low',
    }),
  ];

  const groups = createOwnerGroups(changes, [changes[0], changes[2]]);
  const device = groups.find(group => group.ownerPath === 'class:Device');

  assert.equal(groups.length, 2);
  assert.deepEqual(groups.flatMap(group => group.allChanges.map(item => item.id)).sort(), ['function', 'member', 'property']);
  assert.equal(device.visibleCount, 1);
  assert.equal(device.totalCount, 2);
  assert.equal(device.highestVisibleSeverity, 'Breaking');
  assert.deepEqual(device.confidenceCounts, { High: 1, Medium: 1 });
  assert.deepEqual(device.countsBySeverity, { Breaking: 1 });
  assert.deepEqual(device.countsByEntityKind, { Property: 1 });
});

test('runtime index caches search text and owner while group projection preserves the base index', () => {
  const original = [
    change('class:Vehicle/property:speed', 'Property', { id: 'speed', rationale: 'Needle rationale' }),
    change('class:Vehicle/function:Vehicle::Drive()->Void', 'Function', { id: 'drive' }),
    change('class:Other/property:value', 'Property', { id: 'other' }),
  ];

  const indexed = indexReportChanges(original);
  const baseGroups = createOwnerGroups(indexed, indexed);
  const projected = projectOwnerGroups(baseGroups, [indexed[0]]);

  assert.notEqual(indexed[0], original[0]);
  assert.equal(indexed[0].runtimeOwnerPath, 'class:Vehicle');
  assert.match(indexed[0].runtimeSearchText, /needle rationale/);
  assert.equal(projected.length, baseGroups.length);
  assert.equal(projected.find(group => group.ownerPath === 'class:Vehicle').visibleCount, 1);
  assert.equal(projected.find(group => group.ownerPath === 'class:Other').visibleCount, 0);
  assert.deepEqual(baseGroups.find(group => group.ownerPath === 'class:Vehicle').visibleChanges.map(item => item.id), ['drive', 'speed']);
});

test('explicit user collapse overrides selected expansion while search still expands matches', () => {
  const owner = 'class:Vehicle';
  const initialExpanded = new Set();
  const initialCollapsed = new Set();

  assert.equal(isOwnerExpanded(owner, false, owner, null, initialExpanded, initialCollapsed), true);
  const collapsed = nextOwnerExpansion(owner, true, initialExpanded, initialCollapsed);
  assert.equal(isOwnerExpanded(owner, false, owner, null, collapsed.expandedOwners, collapsed.collapsedOwners), false);
  assert.equal(isOwnerExpanded(owner, true, owner, null, collapsed.expandedOwners, collapsed.collapsedOwners), true);
  const reopened = nextOwnerExpansion(owner, false, collapsed.expandedOwners, collapsed.collapsedOwners);
  assert.equal(isOwnerExpanded(owner, false, owner, null, reopened.expandedOwners, reopened.collapsedOwners), true);
  assert.equal(shouldMaterializeOwnerChildren(false), false);
  assert.equal(shouldMaterializeOwnerChildren(true), true);
});

test('formatOwnerSummary reports facts without gameplay claims', () => {
  const changes = [
    change('class:Device/property:load', 'Property', { id: 'property', severity: 'Breaking' }),
    change('class:Device/function:Device::Reset()->Void', 'Function', {
      id: 'function',
      changeKind: 'Removed',
      confidence: 'High',
    }),
  ];
  const group = createOwnerGroups(changes, changes)[0];

  const summary = formatOwnerSummary(group);

  assert.match(summary, /2 visible changes/);
  assert.match(summary, /1 Property/);
  assert.match(summary, /1 Function/);
  assert.match(summary, /Breaking/);
  assert.doesNotMatch(summary, /Vehicle|Character|Combat|UI/);
});

test('sortChanges is stable for every supported key and leaves input untouched', () => {
  const changes = [
    change('class:Zulu/property:b', 'Property', { id: 'z-b', severity: 'Compatible', changeKind: 'Modified' }),
    change('class:Alpha/function:Alpha::A()->Void', 'Function', { id: 'a-f', severity: 'Breaking', changeKind: 'Removed' }),
    change('class:Alpha/property:a', 'Property', { id: 'a-p-2', severity: 'Breaking', changeKind: 'Modified' }),
    change('class:Alpha/property:a', 'Property', { id: 'a-p-1', severity: 'Breaking', changeKind: 'Modified' }),
  ];
  const originalIds = changes.map(item => item.id);

  assert.deepEqual(sortChanges(changes, 'severity').map(item => item.id), ['a-f', 'a-p-1', 'a-p-2', 'z-b']);
  assert.deepEqual(sortChanges(changes, 'entityPath').map(item => item.id), ['a-f', 'a-p-1', 'a-p-2', 'z-b']);
  assert.deepEqual(sortChanges(changes, 'entityKind').map(item => item.id), ['a-f', 'a-p-1', 'a-p-2', 'z-b']);
  assert.deepEqual(sortChanges(changes, 'changeKind').map(item => item.id), ['a-p-1', 'a-p-2', 'z-b', 'a-f']);
  assert.deepEqual(sortChanges(changes, 'unsupported').map(item => item.id), ['a-f', 'a-p-1', 'a-p-2', 'z-b']);
  assert.deepEqual(changes.map(item => item.id), originalIds);
});

test('sortGroups uses highest visible severity then owner path', () => {
  const changes = [
    change('class:Zulu/property:a', 'Property', { id: 'zulu', severity: 'Breaking' }),
    change('class:Alpha/property:a', 'Property', { id: 'alpha', severity: 'Breaking' }),
    change('class:Beta/property:a', 'Property', { id: 'beta', severity: 'Compatible' }),
  ];
  const groups = createOwnerGroups(changes, changes);

  assert.deepEqual(sortGroups(groups, 'severity').map(group => group.ownerPath), ['class:Alpha', 'class:Zulu', 'class:Beta']);
  assert.deepEqual(sortGroups(groups, 'entityPath').map(group => group.ownerPath), ['class:Alpha', 'class:Beta', 'class:Zulu']);
  assert.deepEqual(groups.map(group => group.ownerPath), ['class:Alpha', 'class:Beta', 'class:Zulu']);
});

test('ReportState round trips complete structured fragments deterministically', () => {
  const changes = [
    change('class:Device/property:load', 'Property', { id: 'property', severity: 'Breaking', confidence: 'High' }),
    change('class:Device/function:Device::Reset()->Void', 'Function', { id: 'function', severity: 'ReviewRequired', confidence: 'Low' }),
  ];
  const groups = createOwnerGroups(changes, changes);
  const state = {
    query: 'load reset',
    severities: ['ReviewRequired', 'Breaking', 'Breaking'],
    categories: ['Property'],
    changeKinds: ['Modified'],
    confidences: ['Low', 'High', 'High'],
    domains: [],
    view: 'flat',
    sort: 'entityPath',
    selection: { kind: 'owner', value: 'class:Device' },
  };

  const fragment = serializeReportState(state);

  assert.equal(fragment, '#q=load+reset&severity=Breaking&severity=ReviewRequired&category=Property&kind=Modified&confidence=High&confidence=Low&view=flat&sort=entityPath&owner=class%3ADevice');
  assert.deepEqual(parseReportState(fragment, changes, groups), {
    query: 'load reset',
    severities: ['Breaking', 'ReviewRequired'],
    categories: ['Property'],
    changeKinds: ['Modified'],
    confidences: ['High', 'Low'],
    domains: [],
    view: 'flat',
    sort: 'entityPath',
    selection: { kind: 'owner', value: 'class:Device' },
  });
});

test('structured fragment ignores unknown values and gives valid change selection precedence', () => {
  const changes = [change('class:Device/property:load', 'Property', { id: 'property', severity: 'Breaking', confidence: 'High' })];
  const groups = createOwnerGroups(changes, changes);
  const fragment = '#unknown=x&severity=Nope&severity=Breaking&severity=Breaking&category=Nope&kind=Nope&confidence=Nope&view=tiles&sort=random&owner=class%3ADevice&change=property';

  assert.deepEqual(parseReportState(fragment, changes, groups), {
    query: '',
    severities: ['Breaking'],
    categories: [],
    changeKinds: [],
    confidences: [],
    domains: [],
    view: 'grouped',
    sort: 'severity',
    selection: { kind: 'change', value: 'property' },
  });
});

test('legacy fragment resolves the matching stable change and malformed encoding does not throw', () => {
  const changes = [change('class:Device/property:load', 'Property', { id: 'property' })];
  const groups = createOwnerGroups(changes, changes);

  assert.deepEqual(parseReportState(`#${stableFragmentId('property')}`, changes, groups).selection, { kind: 'change', value: 'property' });
  assert.doesNotThrow(() => parseReportState('#q=%E0%A4%A&owner=%', changes, groups));
  assert.notEqual(stableFragmentId('owner:a:b'), stableFragmentId('owner:a_3a_b'));
});

test('reconcileSelection clears a filtered away change or owner selection', () => {
  const visibleChange = change('class:Visible/property:a', 'Property', { id: 'visible' });
  const hiddenChange = change('class:Hidden/property:a', 'Property', { id: 'hidden' });
  const visibleGroups = createOwnerGroups([visibleChange], [visibleChange]);
  const base = {
    query: '', severities: [], categories: [], changeKinds: [], confidences: [], view: 'grouped', sort: 'severity',
  };

  assert.equal(reconcileSelection({ ...base, selection: { kind: 'change', value: 'hidden' } }, [visibleChange], visibleGroups).selection, null);
  assert.equal(reconcileSelection({ ...base, selection: { kind: 'owner', value: 'class:Hidden' } }, [visibleChange], visibleGroups).selection, null);
  assert.deepEqual(reconcileSelection({ ...base, selection: { kind: 'change', value: 'visible' } }, [visibleChange], visibleGroups).selection, { kind: 'change', value: 'visible' });
  assert.equal(hiddenChange.id, 'hidden');
});

test('buildChangeInspector preserves ordered deltas rule confidence candidates and hostile text as values', () => {
  const hostile = '</script><img onerror=alert(1)>';
  const selected = change(`class:${hostile}/function:Run()->Void`, 'Function', {
    id: 'hostile',
    changeKind: 'Ambiguous',
    severity: 'ReviewRequired',
    confidence: 'Low',
    ruleCode: 'AMBIGUOUS_FUNCTION_CHANGE',
    rationale: hostile,
    deltas: [
      { field: 'return.type', oldValue: 'Int32', newValue: 'Float' },
      { field: 'parameters[0].type', oldValue: 'String', newValue: 'CName' },
    ],
    relatedCandidates: ['Run(Int32)->Void', hostile],
  });

  const inspector = buildChangeInspector(selected);

  assert.equal(inspector.kind, 'change');
  assert.equal(inspector.title, 'Run()->Void');
  assert.equal(inspector.entityPath, selected.entityPath);
  assert.equal(inspector.severity, 'ReviewRequired');
  assert.equal(inspector.confidence, 'Low');
  assert.equal(inspector.ruleCode, 'AMBIGUOUS_FUNCTION_CHANGE');
  assert.equal(inspector.rationale, hostile);
  assert.deepEqual(inspector.deltas, selected.deltas);
  assert.deepEqual(inspector.relatedCandidates, selected.relatedCandidates);
});

test('buildGroupInspector reports visible totals maximum severity and confidence distribution without aggregate confidence', () => {
  const changes = [
    change('class:Device/property:load', 'Property', { id: 'property', severity: 'Breaking', confidence: 'High' }),
    change('class:Device/function:Device::Reset()->Void', 'Function', { id: 'function', severity: 'ReviewRequired', confidence: 'Low' }),
  ];
  const group = createOwnerGroups(changes, [changes[0]])[0];

  const inspector = buildGroupInspector(group);

  assert.equal(inspector.kind, 'owner');
  assert.equal(inspector.title, 'class:Device');
  assert.equal(inspector.visibleCount, 1);
  assert.equal(inspector.totalCount, 2);
  assert.equal(inspector.severity, 'Breaking');
  assert.deepEqual(inspector.confidenceCounts, { High: 1, Low: 1 });
  assert.equal(Object.hasOwn(inspector, 'confidence'), false);
  assert.equal(inspector.sourceDocumentPath, 'json/classes/Device.json');
});

test('canonical signature is extracted only from function entity paths', () => {
  assert.equal(
    canonicalSignatureFromEntityPath('class:Vehicle/function:Vehicle::Drive(Float, CName)->Bool'),
    'Vehicle::Drive(Float, CName)->Bool');
  assert.equal(
    canonicalSignatureFromEntityPath('global:<global>::Resolve(CName)->Bool'),
    '<global>::Resolve(CName)->Bool');
  assert.equal(canonicalSignatureFromEntityPath('class:Vehicle/property:speed'), null);
  assert.equal(canonicalSignatureFromEntityPath('class:Vehicle'), null);
  assert.equal(canonicalSignatureFromEntityPath('enum:VehicleState'), null);
});

test('copyText reports clipboard success without showing fallback', async () => {
  const writes = [];
  let fallbackCalls = 0;

  const result = await copyText(
    'class:Vehicle',
    value => { writes.push(value); },
    () => { fallbackCalls += 1; });

  assert.deepEqual(result, { copied: true, fallbackShown: false });
  assert.deepEqual(writes, ['class:Vehicle']);
  assert.equal(fallbackCalls, 0);
});

test('copyText uses the manual fallback once when clipboard is missing or rejects', async () => {
  for (const writer of [null, async () => { throw new Error('denied'); }]) {
    const fallbackValues = [];
    const result = await copyText('share me', writer, value => { fallbackValues.push(value); });

    assert.deepEqual(result, { copied: false, fallbackShown: true });
    assert.deepEqual(fallbackValues, ['share me']);
  }
});

test('copyText exposes fallback failure without claiming success', async () => {
  const result = await copyText(
    'share me',
    async () => { throw new Error('denied'); },
    () => { throw new Error('fallback unavailable'); });

  assert.deepEqual(result, { copied: false, fallbackShown: false });
});

test('group filter sort and state helpers process ten thousand hostile changes deterministically', { timeout: 5_000 }, () => {
  const hostile = '</script><img onerror=alert(1)>'.repeat(3);
  const changes = Array.from({ length: 10_000 }, (_, index) => change(
    `class:Owner${String(index % 250).padStart(3, '0')}${hostile}/function:Owner::${index % 20 === 0 ? 'Needle' : 'Run'}${String(index).padStart(5, '0')}()->Void`,
    index % 2 === 0 ? 'Function' : 'Property',
    {
      id: `change-${String(index).padStart(5, '0')}`,
      changeKind: index % 4 === 0 ? 'Modified' : 'Added',
      severity: index % 5 === 0 ? 'Breaking' : 'ReviewRequired',
      confidence: index % 10 === 0 ? 'High' : 'Medium',
      rationale: hostile,
    }));

  const execute = () => {
    const visible = changes.filter(item => matchesFilters(
      item,
      'needle',
      new Set(['Breaking']),
      new Set(['Function']),
      new Set(['Modified']),
      new Set(['High'])));
    const groups = createOwnerGroups(changes, visible).filter(group => group.visibleCount > 0);
    const groupedIds = sortGroups(groups, 'severity')
      .flatMap(group => sortChanges(group.visibleChanges, 'severity').map(item => item.id));
    const flatIds = sortChanges(visible, 'severity').map(item => item.id);
    const urlState = serializeReportState({
      query: 'needle',
      severities: ['Breaking'],
      categories: ['Function'],
      changeKinds: ['Modified'],
      confidences: ['High'],
      view: 'grouped',
      sort: 'severity',
      selection: null,
    });
    return { groups, groupedIds, flatIds, urlState };
  };

  const started = performance.now();
  const first = execute();
  const second = execute();
  const elapsed = performance.now() - started;

  const allGroupedIds = createOwnerGroups(changes, changes).flatMap(group => group.allChanges.map(item => item.id));
  assert.equal(allGroupedIds.length, changes.length);
  assert.equal(new Set(allGroupedIds).size, changes.length);
  assert.deepEqual([...first.groupedIds].sort(), [...first.flatIds].sort());
  assert.deepEqual(second.groupedIds, first.groupedIds);
  assert.deepEqual(second.flatIds, first.flatIds);
  assert.equal(second.urlState, first.urlState);
  console.info(`10,000-change grouped pipeline: ${elapsed.toFixed(2)} ms`);
});

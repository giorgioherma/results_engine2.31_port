export function normalizeSearchText(change) {
  const deltaText = (change.deltas ?? []).flatMap(delta => [delta.field, delta.oldValue, delta.newValue]);
  const values = [change.entityPath, change.ruleCode, change.rationale, ...deltaText, ...(change.relatedCandidates ?? [])];
  return values.filter(value => value !== null && value !== undefined).join(' ').toLowerCase();
}

export function ownerPath(change) {
  if (typeof change?.runtimeOwnerPath === 'string') return change.runtimeOwnerPath;
  const path = String(change?.entityPath ?? '');
  if (path.startsWith('class:')) {
    const memberMarkers = ['/property:', '/function:'];
    const markerIndexes = memberMarkers
      .map(marker => path.indexOf(marker))
      .filter(index => index >= 0);
    return markerIndexes.length ? path.slice(0, Math.min(...markerIndexes)) : path;
  }

  if (path.startsWith('enum:') || path.startsWith('bitfield:')) {
    const memberIndex = path.indexOf('/member:');
    return memberIndex >= 0 ? path.slice(0, memberIndex) : path;
  }

  return path;
}

export function shortEntityIdentity(entityPath) {
  const canonical = String(entityPath ?? '');
  const leaf = canonical.split('/').at(-1) ?? canonical;
  const marker = leaf.indexOf(':');
  return marker >= 0 ? leaf.slice(marker + 1) : leaf;
}

export function humanizeLabel(value) {
  const spaced = String(value ?? '')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .trim();
  if (!spaced) return '';
  const words = spaced.split(/\s+/);
  return words.map((word, index) => {
    if (index === 0 || /^[A-Z0-9]+$/.test(word)) return word;
    return word.toLowerCase();
  }).join(' ');
}

export function activeFilterCount(state) {
  const query = String(state?.query ?? '').trim() ? 1 : 0;
  return query + ['severities', 'categories', 'changeKinds', 'confidences', 'domains']
    .reduce((count, key) => count + new Set(state?.[key] ?? []).size, 0);
}

export function moveVisibleSelection(state, orderedVisibleChanges, delta) {
  const changes = orderedVisibleChanges ?? [];
  if (!changes.length) return { ...state, selection: null };
  const current = state?.selection?.kind === 'change'
    ? changes.findIndex(change => change.id === state.selection.value)
    : -1;
  const direction = delta < 0 ? -1 : 1;
  const nextIndex = current < 0
    ? direction < 0 ? changes.length - 1 : 0
    : Math.max(0, Math.min(changes.length - 1, current + direction));
  return { ...state, selection: { kind: 'change', value: changes[nextIndex].id } };
}

export function indexReportChanges(changes) {
  return (changes ?? []).map(change => ({
    ...change,
    runtimeOwnerPath: ownerPath(change),
    runtimeSearchText: normalizeSearchText(change),
  }));
}

export function sourceDocumentPath(ownerPathValue) {
  const path = String(ownerPathValue ?? '');
  if (path.startsWith('class:') && !path.includes('/')) {
    return `json/classes/${path.slice('class:'.length)}.json`;
  }
  if (path.startsWith('enum:') && !path.includes('/')) {
    return `json/enums/${path.slice('enum:'.length)}.json`;
  }
  if (path.startsWith('bitfield:') && !path.includes('/')) {
    return `json/bitfields/${path.slice('bitfield:'.length)}.json`;
  }
  if (path.startsWith('global:')) {
    return 'json/globals.json';
  }
  return null;
}

export function severityRank(severity) {
  const order = ['Breaking', 'ReviewRequired', 'Compatible', 'Informational'];
  const index = order.indexOf(severity);
  return index >= 0 ? index : order.length;
}

function compareOrdinal(left, right) {
  const leftValue = String(left);
  const rightValue = String(right);
  return leftValue < rightValue ? -1 : leftValue > rightValue ? 1 : 0;
}

function compareChanges(left, right) {
  return compareOrdinal(left.entityPath, right.entityPath) ||
    compareOrdinal(left.changeKind, right.changeKind) ||
    compareOrdinal(left.id, right.id);
}

function countBy(values, selector) {
  const counts = {};
  for (const value of values) {
    const key = selector(value);
    counts[key] = (counts[key] ?? 0) + 1;
  }
  return Object.fromEntries(Object.entries(counts).sort(([left], [right]) => compareOrdinal(left, right)));
}

function materializeOwnerGroup(owner, ownerChanges, visibleIds) {
  const orderedAll = [...ownerChanges].sort(compareChanges);
  const orderedVisible = orderedAll.filter(change => visibleIds.has(change.id));
  const highestVisibleSeverity = orderedVisible.length
    ? [...orderedVisible].sort((left, right) => severityRank(left.severity) - severityRank(right.severity))[0].severity
    : null;
  return {
    ownerPath: owner,
    sourceDocumentPath: sourceDocumentPath(owner),
    allChanges: orderedAll,
    visibleChanges: orderedVisible,
    totalCount: orderedAll.length,
    visibleCount: orderedVisible.length,
    countsBySeverity: countBy(orderedVisible, change => change.severity),
    countsByEntityKind: countBy(orderedVisible, change => change.entityKind),
    highestVisibleSeverity,
    confidenceCounts: countBy(orderedAll, change => change.confidence),
  };
}

export function createOwnerGroups(allChanges, visibleChanges) {
  const visibleIds = new Set((visibleChanges ?? []).map(change => change.id));
  const groups = new Map();
  for (const change of allChanges ?? []) {
    const owner = ownerPath(change);
    if (!groups.has(owner)) {
      groups.set(owner, []);
    }
    groups.get(owner).push(change);
  }

  return [...groups.entries()]
    .sort(([left], [right]) => compareOrdinal(left, right))
    .map(([owner, ownerChanges]) => materializeOwnerGroup(owner, ownerChanges, visibleIds));
}

export function projectOwnerGroups(baseGroups, visibleChanges) {
  const visibleIds = new Set((visibleChanges ?? []).map(change => change.id));
  return (baseGroups ?? []).map(group => materializeOwnerGroup(group.ownerPath, group.allChanges, visibleIds));
}

export function formatOwnerSummary(group) {
  const noun = group.visibleCount === 1 ? 'change' : 'changes';
  const counts = Object.entries(group.countsByEntityKind)
    .map(([kind, count]) => `${count} ${kind}`)
    .join(', ');
  const total = group.visibleCount === group.totalCount
    ? `${group.visibleCount} visible ${noun}`
    : `${group.visibleCount} visible ${noun} of ${group.totalCount} total`;
  const severity = group.highestVisibleSeverity
    ? ` Highest severity: ${humanizeLabel(group.highestVisibleSeverity)}.`
    : '';
  return `${total}${counts ? `: ${counts}.` : '.'}${severity}`;
}

export function buildChangeInspector(change) {
  return {
    kind: 'change',
    title: shortEntityIdentity(change.entityPath),
    entityPath: change.entityPath,
    sourceDocumentPath: sourceDocumentPath(ownerPath(change)),
    summary: `${change.changeKind} ${change.entityKind}. ${change.rationale}`,
    severity: change.severity,
    confidence: change.confidence,
    ruleCode: change.ruleCode,
    rationale: change.rationale,
    deltas: (change.deltas ?? []).map(delta => ({ ...delta })),
    relatedCandidates: [...(change.relatedCandidates ?? [])],
    domains: (change.domains ?? []).map(annotation => ({ ...annotation })),
  };
}

export function buildGroupInspector(group) {
  return {
    kind: 'owner',
    title: group.ownerPath,
    entityPath: group.ownerPath,
    sourceDocumentPath: group.sourceDocumentPath,
    summary: formatOwnerSummary(group),
    severity: group.highestVisibleSeverity,
    visibleCount: group.visibleCount,
    totalCount: group.totalCount,
    countsBySeverity: { ...group.countsBySeverity },
    countsByEntityKind: { ...group.countsByEntityKind },
    confidenceCounts: { ...group.confidenceCounts },
    deltas: [],
    relatedCandidates: [],
  };
}

const SORT_KEYS = new Set(['severity', 'entityPath', 'entityKind', 'changeKind']);

function normalizedSortKey(sortKey) {
  return SORT_KEYS.has(sortKey) ? sortKey : 'severity';
}

export function sortChanges(changes, sortKey) {
  const key = normalizedSortKey(sortKey);
  return [...changes].sort((left, right) => {
    let primary = 0;
    if (key === 'severity') primary = severityRank(left.severity) - severityRank(right.severity);
    if (key === 'entityPath') primary = compareOrdinal(left.entityPath, right.entityPath);
    if (key === 'entityKind') primary = compareOrdinal(left.entityKind, right.entityKind);
    if (key === 'changeKind') primary = compareOrdinal(left.changeKind, right.changeKind);
    return primary || compareChanges(left, right);
  });
}

export function sortGroups(groups, sortKey) {
  const key = normalizedSortKey(sortKey);
  return [...groups].sort((left, right) => {
    const primary = key === 'severity'
      ? severityRank(left.highestVisibleSeverity) - severityRank(right.highestVisibleSeverity)
      : compareOrdinal(left.ownerPath, right.ownerPath);
    return primary || compareOrdinal(left.ownerPath, right.ownerPath);
  });
}

function uniqueSorted(values) {
  return [...new Set(values ?? [])].sort(compareOrdinal);
}

function defaultReportState() {
  return {
    query: '',
    severities: [],
    categories: [],
    changeKinds: [],
    confidences: [],
    domains: [],
    view: 'grouped',
    sort: 'severity',
    selection: null,
  };
}

export function parseReportState(fragment, changes, groups) {
  const state = defaultReportState();
  const payload = String(fragment ?? '').replace(/^#/, '');
  const availableChanges = changes ?? [];
  const availableGroups = groups ?? [];

  if (payload && !payload.includes('=')) {
    const legacy = availableChanges.find(change => stableFragmentId(change.id) === payload);
    if (legacy) state.selection = { kind: 'change', value: legacy.id };
    return state;
  }

  let parameters;
  try {
    parameters = new URLSearchParams(payload);
  } catch {
    return state;
  }

  const allowed = {
    severity: new Set(availableChanges.map(change => change.severity)),
    category: new Set(availableChanges.map(change => change.entityKind)),
    kind: new Set(availableChanges.map(change => change.changeKind)),
    confidence: new Set(availableChanges.map(change => change.confidence)),
    domain: new Set(availableChanges.flatMap(change => (change.domains ?? []).map(annotation => annotation.domainId))),
  };
  const readFilters = key => uniqueSorted(parameters.getAll(key).filter(value => allowed[key].has(value)));

  state.query = parameters.get('q') ?? '';
  state.severities = readFilters('severity');
  state.categories = readFilters('category');
  state.changeKinds = readFilters('kind');
  state.confidences = readFilters('confidence');
  state.domains = readFilters('domain');
  state.view = parameters.get('view') === 'flat' ? 'flat' : 'grouped';
  state.sort = normalizedSortKey(parameters.get('sort'));

  const changeId = parameters.get('change');
  const owner = parameters.get('owner');
  if (changeId && availableChanges.some(change => change.id === changeId)) {
    state.selection = { kind: 'change', value: changeId };
  } else if (owner && availableGroups.some(group => group.ownerPath === owner)) {
    state.selection = { kind: 'owner', value: owner };
  }
  return state;
}

export function serializeReportState(state) {
  const parameters = new URLSearchParams();
  if (state?.query) parameters.append('q', state.query);
  for (const value of uniqueSorted(state?.severities)) parameters.append('severity', value);
  for (const value of uniqueSorted(state?.categories)) parameters.append('category', value);
  for (const value of uniqueSorted(state?.changeKinds)) parameters.append('kind', value);
  for (const value of uniqueSorted(state?.confidences)) parameters.append('confidence', value);
  for (const value of uniqueSorted(state?.domains)) parameters.append('domain', value);
  parameters.append('view', state?.view === 'flat' ? 'flat' : 'grouped');
  parameters.append('sort', normalizedSortKey(state?.sort));
  if (state?.selection?.kind === 'change') parameters.append('change', state.selection.value);
  if (state?.selection?.kind === 'owner') parameters.append('owner', state.selection.value);
  return `#${parameters.toString()}`;
}

export function reconcileSelection(state, visibleChanges, visibleGroups) {
  const selection = state?.selection;
  if (!selection) return { ...state, selection: null };
  const remainsVisible = selection.kind === 'change'
    ? (visibleChanges ?? []).some(change => change.id === selection.value)
    : selection.kind === 'owner' && (visibleGroups ?? []).some(group => group.ownerPath === selection.value && group.visibleCount > 0);
  return remainsVisible ? { ...state } : { ...state, selection: null };
}

export function matchesFilters(change, query, severities, categories, changeKinds, confidences = new Set(), domains = new Set()) {
  const normalizedQuery = String(query ?? '').trim().toLowerCase();
  const searchText = change?.runtimeSearchText ?? normalizeSearchText(change);
  return (!normalizedQuery || searchText.includes(normalizedQuery)) &&
    (!severities?.size || severities.has(change.severity)) &&
    (!categories?.size || categories.has(change.entityKind)) &&
    (!changeKinds?.size || changeKinds.has(change.changeKind)) &&
    (!confidences?.size || confidences.has(change.confidence)) &&
    (!domains?.size || (change.domains ?? []).some(annotation => domains.has(annotation.domainId)));
}

export function stableFragmentId(id) {
  return `change-${String(id).replace(/[^A-Za-z0-9-]/g, character => `_${character.codePointAt(0).toString(16)}_`)}`;
}

export function isOwnerExpanded(owner, searchActive, selectedOwner, selectedChangeOwner, expandedOwners, collapsedOwners) {
  if (searchActive) return true;
  if (collapsedOwners?.has(owner)) return false;
  return expandedOwners?.has(owner) || selectedOwner === owner || selectedChangeOwner === owner;
}

export function nextOwnerExpansion(owner, currentlyExpanded, expandedOwners, collapsedOwners) {
  const nextExpanded = new Set(expandedOwners ?? []);
  const nextCollapsed = new Set(collapsedOwners ?? []);
  if (currentlyExpanded) {
    nextExpanded.delete(owner);
    nextCollapsed.add(owner);
  } else {
    nextCollapsed.delete(owner);
    nextExpanded.add(owner);
  }
  return { expandedOwners: nextExpanded, collapsedOwners: nextCollapsed };
}

export function shouldMaterializeOwnerChildren(expanded) {
  return expanded === true;
}

export function canonicalSignatureFromEntityPath(entityPath) {
  const path = String(entityPath ?? '');
  const memberMarker = '/function:';
  const memberIndex = path.indexOf(memberMarker);
  if (memberIndex >= 0) return path.slice(memberIndex + memberMarker.length) || null;
  return path.startsWith('global:') ? path.slice('global:'.length) || null : null;
}

export async function copyText(text, clipboardWriter, fallbackPresenter) {
  if (typeof clipboardWriter === 'function') {
    try {
      await clipboardWriter(String(text));
      return { copied: true, fallbackShown: false };
    } catch {
      // Local file reports can legitimately be denied clipboard access.
    }
  }

  if (typeof fallbackPresenter === 'function') {
    try {
      await fallbackPresenter(String(text));
      return { copied: false, fallbackShown: true };
    } catch {
      // The caller receives an explicit failure state and must not claim success.
    }
  }

  return { copied: false, fallbackShown: false };
}

export function toggleFilterSelection(currentValues, value) {
  const nextValues = new Set(currentValues ?? []);
  if (nextValues.has(value)) {
    nextValues.delete(value);
  } else {
    nextValues.add(value);
  }
  return nextValues;
}

function selectedValues(container) {
  return new Set([...container.querySelectorAll('button[aria-pressed="true"]')].map(button => button.value));
}

function fillFilter(container, values) {
  for (const value of uniqueSorted(values)) {
    const button = document.createElement('button');
    button.type = 'button';
    button.value = value;
    button.textContent = humanizeLabel(value);
    button.setAttribute('aria-pressed', 'false');
    container.append(button);
  }
}

function bindToggleFilter(container, refresh) {
  container.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button || !container.contains(button)) return;

    const nextValues = toggleFilterSelection(selectedValues(container), button.value);
    for (const filterButton of container.querySelectorAll('button')) {
      filterButton.setAttribute('aria-pressed', String(nextValues.has(filterButton.value)));
    }
    refresh();
  });
}

function applyFilterSelection(container, values) {
  const selected = new Set(values);
  for (const button of container.querySelectorAll('button')) {
    button.setAttribute('aria-pressed', String(selected.has(button.value)));
  }
}

function addText(parent, tag, text, className) {
  const element = document.createElement(tag);
  element.textContent = text;
  if (className) element.className = className;
  parent.append(element);
  return element;
}

function renderSummary(data) {
  const container = document.getElementById('summary-cards');
  container.replaceChildren();
  const values = [['Total', data.summary.total], ...Object.entries(data.summary.bySeverity)];
  for (const [label, count] of values) {
    const card = document.createElement('article');
    card.className = 'card';
    addText(card, 'span', humanizeLabel(label));
    addText(card, 'strong', String(count));
    container.append(card);
  }
}

function deltaValues(change, property) {
  return (change.deltas ?? []).map(delta => `${delta.field}: ${delta[property] ?? 'null'}`).join('\n');
}

function renderFlatView(changes, state) {
  const body = document.getElementById('change-rows');
  body.replaceChildren();
  const fragment = document.createDocumentFragment();
  for (const change of changes) {
    const row = document.createElement('tr');
    row.id = stableFragmentId(change.id);
    const selected = state.selection?.kind === 'change' && state.selection.value === change.id;
    row.dataset.selected = String(selected);
    row.dataset.selectedChange = String(selected);
    const entityCell = document.createElement('td');
    const link = document.createElement('a');
    link.href = serializeReportState({ ...state, selection: { kind: 'change', value: change.id } });
    link.dataset.changeId = change.id;
    link.setAttribute('aria-current', String(selected));
    link.textContent = change.entityPath;
    entityCell.append(link);
    appendDomains(entityCell, change.domains);
    row.append(entityCell);
    addText(row, 'td', humanizeLabel(change.severity), `severity-${change.severity}`);
    addText(row, 'td', humanizeLabel(change.entityKind));
    addText(row, 'td', humanizeLabel(change.changeKind));
    addText(row, 'td', deltaValues(change, 'oldValue'), 'values');
    addText(row, 'td', deltaValues(change, 'newValue'), 'values');
    const rule = document.createElement('td');
    rule.className = 'rule';
    addText(rule, 'strong', change.ruleCode);
    addText(rule, 'span', change.rationale);
    row.append(rule);
    fragment.append(row);
  }
  body.append(fragment);
}

function ownerFragmentId(owner) {
  return stableFragmentId(`owner:${owner}`);
}

function appendDomains(parent, domains) {
  if (!(domains ?? []).length) return;
  const list = document.createElement('div');
  list.className = 'domain-list';
  for (const annotation of domains) {
    const chip = addText(list, 'span', `${annotation.domainId} · ${annotation.confidence}`, 'domain-chip');
    chip.dataset.domain = annotation.domainId;
  }
  parent.append(list);
}

function renderGroupedView(groups, state, expandedOwners, collapsedOwners, searchActive) {
  const container = document.getElementById('change-groups');
  container.replaceChildren();
  const fragment = document.createDocumentFragment();
  const selectedChange = state.selection?.kind === 'change'
    ? groups.flatMap(group => group.visibleChanges).find(change => change.id === state.selection.value)
    : null;
  const selectedChangeOwner = selectedChange ? ownerPath(selectedChange) : null;

  for (const group of groups) {
    const selectedOwner = state.selection?.kind === 'owner' && state.selection.value === group.ownerPath;
    const expanded = isOwnerExpanded(
      group.ownerPath,
      searchActive,
      selectedOwner ? group.ownerPath : null,
      selectedChangeOwner,
      expandedOwners,
      collapsedOwners);
    const article = document.createElement('article');
    article.className = 'change-group';
    article.id = ownerFragmentId(group.ownerPath);
    article.dataset.selectedOwner = String(selectedOwner || selectedChangeOwner === group.ownerPath);

    const toggle = document.createElement('button');
    toggle.type = 'button';
    toggle.className = 'group-toggle';
    toggle.dataset.ownerPath = group.ownerPath;
    toggle.setAttribute('aria-expanded', String(expanded));
    toggle.setAttribute('aria-current', String(selectedOwner));
    const childrenId = `${article.id}-children`;
    toggle.setAttribute('aria-controls', childrenId);
    addText(toggle, 'span', group.ownerPath, 'group-owner');
    addText(toggle, 'span', `${group.visibleCount}/${group.totalCount}`, 'group-count');
    addText(toggle, 'span', humanizeLabel(group.highestVisibleSeverity ?? 'No visible changes'), `group-severity severity-${group.highestVisibleSeverity ?? 'None'}`);
    article.append(toggle);

    const children = document.createElement('div');
    children.id = childrenId;
    children.className = 'group-children';
    children.hidden = !expanded;
    if (shouldMaterializeOwnerChildren(expanded)) {
      for (const change of group.visibleChanges) {
        const item = document.createElement('div');
        item.className = 'group-change';
        item.id = stableFragmentId(change.id);
        const selected = state.selection?.kind === 'change' && state.selection.value === change.id;
        item.dataset.selectedChange = String(selected);
        const select = document.createElement('button');
        select.type = 'button';
        select.className = 'change-select';
        select.dataset.changeId = change.id;
        select.setAttribute('aria-current', String(selected));
        select.textContent = change.entityPath;
        item.append(select);
        appendDomains(item, change.domains);
        addText(item, 'span', humanizeLabel(change.severity), `change-meta severity-${change.severity}`);
        addText(item, 'span', humanizeLabel(change.entityKind), 'change-meta');
        addText(item, 'span', humanizeLabel(change.changeKind), 'change-meta');
        children.append(item);
      }
    }
    article.append(children);
    fragment.append(article);
  }
  container.append(fragment);
}

function appendFact(container, label, value) {
  const wrapper = document.createElement('div');
  addText(wrapper, 'dt', label);
  addText(wrapper, 'dd', value ?? 'Not available');
  container.append(wrapper);
}

function renderInspector(model) {
  const inspector = document.getElementById('entity-inspector');
  const workspace = document.getElementById('change-workspace');
  const fallback = document.getElementById('copy-fallback');
  if (!model) {
    inspector.hidden = true;
    workspace.classList.remove('has-selection');
    fallback.hidden = true;
    document.getElementById('inspector-selection-status').textContent = '';
    document.getElementById('inspector-canonical').textContent = '';
    return;
  }

  workspace.classList.add('has-selection');
  inspector.hidden = false;
  document.getElementById('inspector-heading').textContent = model.title;
  document.getElementById('inspector-selection-status').textContent = `Selected ${model.entityPath}`;
  document.getElementById('inspector-canonical').textContent = model.entityPath;
  document.getElementById('inspector-source').textContent = model.sourceDocumentPath ?? 'No deterministic source document';
  document.getElementById('inspector-summary').textContent = model.summary;
  document.getElementById('inspector-copy-feedback').textContent = '';
  document.getElementById('copy-fallback-value').value = '';
  fallback.hidden = true;

  const facts = document.getElementById('inspector-facts');
  facts.replaceChildren();
  appendFact(facts, model.kind === 'owner' ? 'Highest severity' : 'Severity', humanizeLabel(model.severity));
  if (model.kind === 'change') {
    appendFact(facts, 'Confidence', humanizeLabel(model.confidence));
    appendFact(facts, 'Rule', model.ruleCode);
    appendFact(facts, 'Domains', model.domains.map(annotation => `${annotation.domainId} (${annotation.confidence})`).join(', ') || 'Unknown');
  } else {
    appendFact(facts, 'Visible / total', `${model.visibleCount} / ${model.totalCount}`);
    appendFact(facts, 'Confidence distribution', Object.entries(model.confidenceCounts).map(([key, count]) => `${humanizeLabel(key)}: ${count}`).join(', '));
  }

  const deltas = document.getElementById('inspector-deltas');
  deltas.replaceChildren();
  if (model.deltas.length) {
    for (const delta of model.deltas) {
      const row = document.createElement('div');
      row.className = 'delta';
      addText(row, 'strong', delta.field);
      addText(row, 'span', `Before: ${delta.oldValue ?? 'null'}`, 'delta-before');
      addText(row, 'span', `After: ${delta.newValue ?? 'null'}`, 'delta-after');
      deltas.append(row);
    }
  } else {
    addText(deltas, 'p', 'Select an individual change to inspect its changed fields.');
  }

  const relatedSection = document.getElementById('inspector-related-section');
  const related = document.getElementById('inspector-related');
  related.replaceChildren();
  relatedSection.hidden = model.relatedCandidates.length === 0;
  for (const candidate of model.relatedCandidates) addText(related, 'li', candidate);
  document.querySelector('[data-copy="signature"]').hidden = canonicalSignatureFromEntityPath(model.entityPath) === null;
}

function applyStateToControls(state, controls) {
  controls.search.value = state.query;
  applyFilterSelection(controls.severity, state.severities);
  applyFilterSelection(controls.category, state.categories);
  applyFilterSelection(controls.changeKind, state.changeKinds);
  applyFilterSelection(controls.confidence, state.confidences);
  applyFilterSelection(controls.domain, state.domains);
  controls.grouped.setAttribute('aria-pressed', String(state.view === 'grouped'));
  controls.flat.setAttribute('aria-pressed', String(state.view === 'flat'));
  controls.sort.value = state.sort;
}

function readStateFromControls(previousState, controls) {
  return {
    query: controls.search.value,
    severities: uniqueSorted(selectedValues(controls.severity)),
    categories: uniqueSorted(selectedValues(controls.category)),
    changeKinds: uniqueSorted(selectedValues(controls.changeKind)),
    confidences: uniqueSorted(selectedValues(controls.confidence)),
    domains: uniqueSorted(selectedValues(controls.domain)),
    view: controls.flat.getAttribute('aria-pressed') === 'true' ? 'flat' : 'grouped',
    sort: normalizedSortKey(controls.sort.value),
    selection: previousState.selection,
  };
}

function startReport() {
  const data = JSON.parse(document.getElementById('report-data').textContent);
  const controls = {
    search: document.getElementById('search'),
    severity: document.getElementById('severity-filter'),
    category: document.getElementById('category-filter'),
    changeKind: document.getElementById('change-kind-filter'),
    confidence: document.getElementById('confidence-filter'),
    domain: document.getElementById('domain-filter'),
    grouped: document.getElementById('view-grouped'),
    flat: document.getElementById('view-flat'),
    sort: document.getElementById('sort-order'),
  };
  fillFilter(controls.severity, data.changes.map(change => change.severity));
  fillFilter(controls.category, data.changes.map(change => change.entityKind));
  fillFilter(controls.changeKind, data.changes.map(change => change.changeKind));
  fillFilter(controls.confidence, data.changes.map(change => change.confidence));
  fillFilter(controls.domain, data.changes.flatMap(change => (change.domains ?? []).map(annotation => annotation.domainId)));
  renderSummary(data);

  const changes = indexReportChanges(data.changes);
  const changesById = new Map(changes.map(change => [change.id, change]));
  const allGroups = createOwnerGroups(changes, changes);
  let expandedOwners = new Set();
  let collapsedOwners = new Set();
  let state = parseReportState(window.location.hash, changes, allGroups);
  let currentInspectorModel = null;
  let currentOrderedChanges = [];
  let focusInspectorAfterRefresh = false;
  let focusOwnerAfterRefresh = null;
  let lastLocationHash = window.location.hash;
  applyStateToControls(state, controls);

  const expandStateSelection = () => {
    let owner = null;
    if (state.selection?.kind === 'owner') owner = state.selection.value;
    if (state.selection?.kind === 'change') owner = ownerPath(changesById.get(state.selection.value));
    if (owner === null) return;
    expandedOwners.add(owner);
    collapsedOwners.delete(owner);
  };
  expandStateSelection();

  const writeLocation = mode => {
    if (!mode) return;
    const fragment = serializeReportState(state);
    if (window.location.hash !== fragment) window.history[`${mode}State`]({}, '', fragment);
    lastLocationHash = window.location.hash;
  };

  const selectedInspector = (visibleChanges, groups) => {
    if (state.selection?.kind === 'change') {
      const selected = visibleChanges.find(change => change.id === state.selection.value);
      return selected ? buildChangeInspector(selected) : null;
    }
    if (state.selection?.kind === 'owner') {
      const selected = groups.find(group => group.ownerPath === state.selection.value);
      return selected ? buildGroupInspector(selected) : null;
    }
    return null;
  };

  let refreshReport;
  const selectOwner = (owner, moveFocus) => {
    state = { ...readStateFromControls(state, controls), selection: { kind: 'owner', value: owner } };
    focusOwnerAfterRefresh = moveFocus ? owner : null;
    refreshReport('push', false);
  };
  const selectChange = (id, moveFocus) => {
    state = { ...readStateFromControls(state, controls), selection: { kind: 'change', value: id } };
    expandStateSelection();
    focusInspectorAfterRefresh = moveFocus;
    refreshReport('push', false);
  };

  refreshReport = (historyMode = 'replace', scrollToSelection = false) => {
    state = readStateFromControls(state, controls);
    const visibleChanges = changes.filter(change => matchesFilters(
      change,
      state.query,
      new Set(state.severities),
      new Set(state.categories),
      new Set(state.changeKinds),
      new Set(state.confidences),
      new Set(state.domains)));
    const visibleGroups = projectOwnerGroups(allGroups, visibleChanges).filter(group => group.visibleCount > 0);
    state = reconcileSelection(state, visibleChanges, visibleGroups);
    applyStateToControls(state, controls);

    const orderedChanges = sortChanges(visibleChanges, state.sort);
    currentOrderedChanges = orderedChanges;
    const orderedGroups = sortGroups(visibleGroups, state.sort);
    const groupedView = state.view === 'grouped';
    document.getElementById('change-groups').hidden = !groupedView;
    document.getElementById('change-table').hidden = groupedView;

    if (groupedView) {
      renderGroupedView(orderedGroups, state, expandedOwners, collapsedOwners, Boolean(state.query.trim()));
      document.getElementById('change-rows').replaceChildren();
    } else {
      document.getElementById('change-groups').replaceChildren();
      renderFlatView(orderedChanges, state);
    }
    currentInspectorModel = selectedInspector(visibleChanges, visibleGroups);
    renderInspector(currentInspectorModel);
    document.getElementById('result-count').textContent = `${visibleChanges.length} matching changes in ${visibleGroups.length} owners`;
    const filterCount = activeFilterCount(state);
    document.getElementById('active-filter-count').textContent = filterCount === 0
      ? 'No active filters'
      : `${filterCount} active ${filterCount === 1 ? 'filter' : 'filters'}`;
    document.getElementById('clear-filters').disabled = filterCount === 0;
    const selectedChangeIndex = state.selection?.kind === 'change'
      ? orderedChanges.findIndex(change => change.id === state.selection.value)
      : -1;
    document.getElementById('inspector-previous').disabled = selectedChangeIndex <= 0;
    document.getElementById('inspector-next').disabled = selectedChangeIndex < 0 || selectedChangeIndex >= orderedChanges.length - 1;
    writeLocation(historyMode);

    if (scrollToSelection && state.selection) {
      const targetId = state.selection.kind === 'change'
        ? stableFragmentId(state.selection.value)
        : ownerFragmentId(state.selection.value);
      document.getElementById(targetId)?.scrollIntoView({ block: 'nearest' });
    }
    if (focusOwnerAfterRefresh !== null) {
      const ownerButton = [...document.querySelectorAll('button[data-owner-path]')]
        .find(button => button.dataset.ownerPath === focusOwnerAfterRefresh);
      ownerButton?.focus();
    } else if (focusInspectorAfterRefresh && currentInspectorModel) {
      document.getElementById('inspector-heading').focus();
    }
    focusOwnerAfterRefresh = null;
    focusInspectorAfterRefresh = false;
  };

  let searchTimer = null;
  controls.search.addEventListener('input', () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(() => refreshReport('replace'), 120);
  });
  bindToggleFilter(controls.severity, () => refreshReport('replace'));
  bindToggleFilter(controls.category, () => refreshReport('replace'));
  bindToggleFilter(controls.changeKind, () => refreshReport('replace'));
  bindToggleFilter(controls.confidence, () => refreshReport('replace'));
  bindToggleFilter(controls.domain, () => refreshReport('replace'));
  controls.sort.addEventListener('change', () => refreshReport('replace'));
  document.getElementById('clear-filters').addEventListener('click', () => {
    state = {
      ...state,
      query: '',
      severities: [],
      categories: [],
      changeKinds: [],
      confidences: [],
      domains: [],
    };
    applyStateToControls(state, controls);
    refreshReport('replace');
  });
  controls.grouped.addEventListener('click', () => {
    controls.grouped.setAttribute('aria-pressed', 'true');
    controls.flat.setAttribute('aria-pressed', 'false');
    refreshReport('replace');
  });
  controls.flat.addEventListener('click', () => {
    controls.grouped.setAttribute('aria-pressed', 'false');
    controls.flat.setAttribute('aria-pressed', 'true');
    refreshReport('replace');
  });

  document.getElementById('change-groups').addEventListener('click', event => {
    const changeButton = event.target.closest('button[data-change-id]');
    if (changeButton) {
      selectChange(changeButton.dataset.changeId, event.detail === 0);
      return;
    }
    const toggle = event.target.closest('button[data-owner-path]');
    if (!toggle) return;
    const owner = toggle.dataset.ownerPath;
    const next = nextOwnerExpansion(owner, toggle.getAttribute('aria-expanded') === 'true', expandedOwners, collapsedOwners);
    expandedOwners = next.expandedOwners;
    collapsedOwners = next.collapsedOwners;
    selectOwner(owner, event.detail === 0);
  });
  document.getElementById('change-table').addEventListener('click', event => {
    const link = event.target.closest('a[data-change-id]');
    if (!link) return;
    event.preventDefault();
    selectChange(link.dataset.changeId, event.detail === 0);
  });

  document.getElementById('inspector-close').addEventListener('click', () => {
    state = { ...readStateFromControls(state, controls), selection: null };
    refreshReport('push', false);
    document.getElementById('changes-heading').focus();
  });
  const navigateSelection = delta => {
    state = moveVisibleSelection(readStateFromControls(state, controls), currentOrderedChanges, delta);
    expandStateSelection();
    focusInspectorAfterRefresh = true;
    refreshReport('push', true);
  };
  document.getElementById('inspector-previous').addEventListener('click', () => navigateSelection(-1));
  document.getElementById('inspector-next').addEventListener('click', () => navigateSelection(1));
  document.getElementById('back-to-filters').addEventListener('click', () => {
    const heading = document.getElementById('filter-heading');
    heading.scrollIntoView({ block: 'start' });
    heading.focus();
  });

  const showManualFallback = value => {
    const fallback = document.getElementById('copy-fallback');
    const input = document.getElementById('copy-fallback-value');
    input.value = value;
    fallback.hidden = false;
    input.focus();
    input.select();
  };
  document.getElementById('inspector-actions').addEventListener('click', async event => {
    const button = event.target.closest('button[data-copy]');
    if (!button || !currentInspectorModel) return;

    let value = null;
    if (button.dataset.copy === 'entity') value = currentInspectorModel.entityPath;
    if (button.dataset.copy === 'signature') value = canonicalSignatureFromEntityPath(currentInspectorModel.entityPath);
    if (button.dataset.copy === 'link') value = window.location.href;
    if (value === null) return;

    const writer = navigator.clipboard?.writeText
      ? text => navigator.clipboard.writeText(text)
      : null;
    const result = await copyText(value, writer, showManualFallback);
    const feedback = document.getElementById('inspector-copy-feedback');
    if (result.copied) {
      document.getElementById('copy-fallback').hidden = true;
      document.getElementById('copy-fallback-value').value = '';
      feedback.textContent = 'Copied to clipboard.';
    } else if (result.fallbackShown) {
      feedback.textContent = 'Clipboard unavailable. Copy the selected text manually.';
    } else {
      feedback.textContent = 'Unable to prepare text for copying.';
    }
  });

  const restoreLocation = () => {
    if (window.location.hash === lastLocationHash) return;
    lastLocationHash = window.location.hash;
    state = parseReportState(window.location.hash, changes, allGroups);
    expandStateSelection();
    applyStateToControls(state, controls);
    refreshReport(null, true);
  };
  window.addEventListener('popstate', restoreLocation);
  window.addEventListener('hashchange', restoreLocation);
  refreshReport('replace', true);
}

if (typeof document !== 'undefined') {
  startReport();
}

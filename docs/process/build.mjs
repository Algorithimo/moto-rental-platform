// Builds BPMN 2.0 files (.bpmn) and matching SVG drawings from the small models below.
// Usage: node docs/process/build.mjs
// The .bpmn files are standard BPMN 2.0 XML and open in bpmn.io or Camunda Modeler.
// The .svg files are drawn from the same coordinates so GitHub can show them in Markdown.
import { writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const OUT = dirname(fileURLToPath(import.meta.url));
const COL0 = 140, STEP = 150;
const SIZE = { start: [36, 36], end: [36, 36], gateway: [50, 50], task: [110, 64] };
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const wrap = (text, max) => { const out = []; let line = ''; for (const w of text.split(' ')) { if ((line + ' ' + w).trim().length > max) { out.push(line); line = w; } else line = (line + ' ' + w).trim(); } if (line) out.push(line); return out; };

function layout(model) {
  const nodes = {};
  for (const n of model.nodes) {
    const kind = n.type === 'start' || n.type === 'end' || n.type === 'gateway' ? n.type : 'task';
    const [w, h] = SIZE[kind];
    const cx = COL0 + n.col * STEP, cy = model.rows[n.row];
    nodes[n.id] = { ...n, kind, w, h, cx, cy, x: cx - w / 2, y: cy - h / 2 };
  }
  const flows = model.flows.map((f, i) => {
    const a = nodes[f.from], b = nodes[f.to]; let pts;
    if (a.cy === b.cy) pts = [[a.x + a.w, a.cy], [b.x, b.cy]];
    else if (a.cx === b.cx) pts = a.cy < b.cy ? [[a.cx, a.y + a.h], [b.cx, b.y]] : [[a.cx, a.y], [b.cx, b.y + b.h]];
    else if (f.vfirst) pts = [[a.cx, a.cy < b.cy ? a.y + a.h : a.y], [a.cx, b.cy], [b.x, b.cy]];
    else pts = [[a.x + a.w, a.cy], [b.cx, a.cy], [b.cx, a.cy < b.cy ? b.y : b.y + b.h]];
    return { ...f, id: 'Flow_' + model.key + '_' + (i + 1), pts };
  });
  const notes = (model.notes || []).map((t, i) => {
    const b = nodes[t.target], h = t.h || 62;
    const px = Math.max(t.x, Math.min(b.cx, t.x + t.w)), py = Math.max(t.y, Math.min(b.cy, t.y + h));
    const dx = px - b.cx, dy = py - b.cy, len = Math.hypot(dx, dy) || 1, r = Math.min(b.w, b.h) / 2 + (b.kind === 'task' ? 14 : 2);
    return { ...t, h, id: 'Note_' + model.key + '_' + (i + 1), assoc: 'Assoc_' + model.key + '_' + (i + 1), pts: [[px, py], [Math.round(b.cx + dx / len * r), Math.round(b.cy + dy / len * r)]] };
  });
  return { nodes, flows, notes };
}

const TAG = { start: 'startEvent', end: 'endEvent', gateway: 'exclusiveGateway', user: 'userTask', service: 'serviceTask', send: 'sendTask' };

function toBpmn(model, L) {
  const x = [];
  x.push('<?xml version="1.0" encoding="UTF-8"?>');
  x.push('<bpmn:definitions xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL" xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI" xmlns:dc="http://www.omg.org/spec/DD/20100524/DC" xmlns:di="http://www.omg.org/spec/DD/20100524/DI" id="Definitions_' + model.key + '" targetNamespace="https://github.com/Algorithimo/moto-rental-platform">');
  x.push('  <bpmn:collaboration id="Collab_' + model.key + '">');
  for (const p of model.pools) x.push('    <bpmn:participant id="' + p.id + '" name="' + esc(p.name) + '" processRef="Process_' + p.id + '" />');
  for (const f of L.flows.filter(f => f.message)) x.push('    <bpmn:messageFlow id="' + f.id + '" name="' + esc(f.label || '') + '" sourceRef="' + f.from + '" targetRef="' + f.to + '" />');
  x.push('  </bpmn:collaboration>');
  for (const p of model.pools) {
    const mine = Object.values(L.nodes).filter(n => n.pool === p.id);
    x.push('  <bpmn:process id="Process_' + p.id + '" name="' + esc(p.name) + '" isExecutable="false">');
    if (p.lanes) {
      x.push('    <bpmn:laneSet id="LaneSet_' + p.id + '">');
      for (const l of p.lanes) { x.push('      <bpmn:lane id="' + l.id + '" name="' + esc(l.name) + '">'); for (const n of mine.filter(n => n.lane === l.id)) x.push('        <bpmn:flowNodeRef>' + n.id + '</bpmn:flowNodeRef>'); x.push('      </bpmn:lane>'); }
      x.push('    </bpmn:laneSet>');
    }
    for (const n of mine) {
      x.push('    <bpmn:' + TAG[n.type] + ' id="' + n.id + '" name="' + esc(n.name) + '">');
      for (const f of L.flows.filter(f => !f.message && f.to === n.id)) x.push('      <bpmn:incoming>' + f.id + '</bpmn:incoming>');
      for (const f of L.flows.filter(f => !f.message && f.from === n.id)) x.push('      <bpmn:outgoing>' + f.id + '</bpmn:outgoing>');
      if (n.message) x.push('      <bpmn:messageEventDefinition id="Msg_' + n.id + '" />');
      x.push('    </bpmn:' + TAG[n.type] + '>');
    }
    for (const f of L.flows.filter(f => !f.message && L.nodes[f.from].pool === p.id)) x.push('    <bpmn:sequenceFlow id="' + f.id + '"' + (f.label ? ' name="' + esc(f.label) + '"' : '') + ' sourceRef="' + f.from + '" targetRef="' + f.to + '" />');
    for (const t of L.notes.filter(t => L.nodes[t.target].pool === p.id)) {
      x.push('    <bpmn:textAnnotation id="' + t.id + '"><bpmn:text>' + esc(t.text) + '</bpmn:text></bpmn:textAnnotation>');
      x.push('    <bpmn:association id="' + t.assoc + '" sourceRef="' + t.id + '" targetRef="' + t.target + '" />');
    }
    x.push('  </bpmn:process>');
  }
  const b = (id, r, extra) => '      <bpmndi:BPMNShape id="' + id + '_di" bpmnElement="' + id + '"' + (extra || '') + '><dc:Bounds x="' + r[0] + '" y="' + r[1] + '" width="' + r[2] + '" height="' + r[3] + '" /></bpmndi:BPMNShape>';
  const e = (id, pts) => '      <bpmndi:BPMNEdge id="' + id + '_di" bpmnElement="' + id + '">' + pts.map(p => '<di:waypoint x="' + p[0] + '" y="' + p[1] + '" />').join('') + '</bpmndi:BPMNEdge>';
  x.push('  <bpmndi:BPMNDiagram id="Diagram_' + model.key + '">');
  x.push('    <bpmndi:BPMNPlane id="Plane_' + model.key + '" bpmnElement="Collab_' + model.key + '">');
  for (const p of model.pools) { x.push(b(p.id, [30, p.y, model.width - 30, p.h], ' isHorizontal="true"')); for (const l of p.lanes || []) x.push(b(l.id, [60, l.y, model.width - 60, l.h], ' isHorizontal="true"')); }
  for (const n of Object.values(L.nodes)) x.push(b(n.id, [n.x, n.y, n.w, n.h], n.kind === 'gateway' ? ' isMarkerVisible="true"' : ''));
  for (const t of L.notes) x.push(b(t.id, [t.x, t.y, t.w, t.h]));
  for (const f of L.flows) x.push(e(f.id, f.pts));
  for (const t of L.notes) x.push(e(t.assoc, t.pts));
  x.push('    </bpmndi:BPMNPlane>');
  x.push('  </bpmndi:BPMNDiagram>');
  x.push('</bpmn:definitions>');
  return x.join('\n') + '\n';
}

function toSvg(model, L) {
  const INK = '#22242a', SOFT = '#5f6672', WARN = '#b45309', s = [];
  const lines = (arr, cx, cy, size, fill, anchor, weight) => arr.map((t, i) => '<text x="' + cx + '" y="' + (cy + (i - (arr.length - 1) / 2) * (size + 3)) + '" font-size="' + size + '" fill="' + fill + '" text-anchor="' + (anchor || 'middle') + '" dominant-baseline="central"' + (weight ? ' font-weight="' + weight + '"' : '') + '>' + esc(t) + '</text>').join('');
  s.push('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + (model.width + 20) + ' ' + (model.height + 20) + '" font-family="Segoe UI, Helvetica, Arial, sans-serif" role="img" aria-label="' + esc(model.title) + '">');
  s.push('<defs><marker id="arr" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="9" markerHeight="9" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="' + INK + '"/></marker><marker id="arro" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="10" markerHeight="10" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="#ffffff" stroke="' + INK + '"/></marker></defs>');
  s.push('<rect width="100%" height="100%" fill="#ffffff"/>');
  for (const p of model.pools) {
    s.push('<rect x="30" y="' + p.y + '" width="' + (model.width - 30) + '" height="' + p.h + '" fill="#ffffff" stroke="' + INK + '" stroke-width="1.5"/>');
    s.push('<line x1="60" y1="' + p.y + '" x2="60" y2="' + (p.y + p.h) + '" stroke="' + INK + '" stroke-width="1.5"/>');
    s.push('<text transform="translate(45,' + (p.y + p.h / 2) + ') rotate(-90)" font-size="12" font-weight="600" fill="' + INK + '" text-anchor="middle" dominant-baseline="central">' + esc(p.name) + '</text>');
    for (const l of p.lanes || []) {
      s.push('<rect x="60" y="' + l.y + '" width="' + (model.width - 60) + '" height="' + l.h + '" fill="none" stroke="' + INK + '" stroke-width="1"/>');
      s.push('<text transform="translate(75,' + (l.y + l.h / 2) + ') rotate(-90)" font-size="11.5" fill="' + INK + '" text-anchor="middle" dominant-baseline="central">' + esc(l.name) + '</text>');
    }
  }
  for (const f of L.flows) {
    const d = f.pts.map((p, i) => (i ? 'L' : 'M') + p[0] + ',' + p[1]).join(' ');
    if (f.message) { s.push('<path d="' + d + '" fill="none" stroke="' + INK + '" stroke-width="1.3" stroke-dasharray="6 4" marker-end="url(#arro)"/>'); s.push('<circle cx="' + f.pts[0][0] + '" cy="' + f.pts[0][1] + '" r="4" fill="#ffffff" stroke="' + INK + '"/>'); }
    else s.push('<path d="' + d + '" fill="none" stroke="' + INK + '" stroke-width="1.3" marker-end="url(#arr)"/>');
    if (f.label) { const a = f.pts[0], b = f.pts[1], vert = a[0] === b[0]; s.push(vert ? '<text x="' + (a[0] + 8) + '" y="' + (a[1] + (b[1] > a[1] ? 16 : -16)) + '" font-size="11" fill="' + SOFT + '">' + esc(f.label) + '</text>' : '<text x="' + (a[0] + 6) + '" y="' + (a[1] - 7) + '" font-size="11" fill="' + SOFT + '">' + esc(f.label) + '</text>'); }
  }
  for (const t of L.notes) {
    const c = t.divergence ? WARN : SOFT;
    s.push('<path d="M' + t.pts[0][0] + ',' + t.pts[0][1] + ' L' + t.pts[1][0] + ',' + t.pts[1][1] + '" stroke="' + c + '" stroke-width="1.2" stroke-dasharray="2 4" fill="none"/>');
    if (t.divergence) s.push('<rect x="' + t.x + '" y="' + t.y + '" width="' + t.w + '" height="' + t.h + '" fill="#fff7ed"/>');
    s.push('<path d="M' + (t.x + 12) + ',' + t.y + ' L' + t.x + ',' + t.y + ' L' + t.x + ',' + (t.y + t.h) + ' L' + (t.x + 12) + ',' + (t.y + t.h) + '" fill="none" stroke="' + c + '" stroke-width="1.5"/>');
    const ls = wrap(t.text, Math.floor((t.w - 16) / 5.9));
    s.push(lines(ls, t.x + 10, t.y + t.h / 2, 11, INK, 'start'));
  }
  for (const n of Object.values(L.nodes)) {
    if (n.kind === 'task') {
      s.push('<rect x="' + n.x + '" y="' + n.y + '" width="' + n.w + '" height="' + n.h + '" rx="9" fill="#ffffff" stroke="' + INK + '" stroke-width="1.5"/>');
      s.push(lines(wrap(n.name, 17), n.cx, n.cy, 11, INK));
    } else if (n.kind === 'gateway') {
      s.push('<path d="M' + n.cx + ',' + n.y + ' L' + (n.x + n.w) + ',' + n.cy + ' L' + n.cx + ',' + (n.y + n.h) + ' L' + n.x + ',' + n.cy + ' z" fill="#ffffff" stroke="' + INK + '" stroke-width="1.5"/>');
      s.push('<path d="M' + (n.cx - 8) + ',' + (n.cy - 8) + ' L' + (n.cx + 8) + ',' + (n.cy + 8) + ' M' + (n.cx + 8) + ',' + (n.cy - 8) + ' L' + (n.cx - 8) + ',' + (n.cy + 8) + '" stroke="' + INK + '" stroke-width="2.5"/>');
      if (n.labelLeft) s.push(lines(wrap(n.name, 16), n.cx - 12, n.y - 2 - (wrap(n.name, 16).length - 1) * 7, 11, INK, 'end'));
      else s.push(lines(wrap(n.name, 18), n.cx, n.y - 6 - (wrap(n.name, 18).length - 1) * 7, 11, INK));
    } else {
      s.push('<circle cx="' + n.cx + '" cy="' + n.cy + '" r="18" fill="#ffffff" stroke="' + INK + '" stroke-width="' + (n.kind === 'end' ? 4 : 1.5) + '"/>');
      if (n.message) s.push('<path d="M' + (n.cx - 10) + ',' + (n.cy - 7) + ' h20 v14 h-20 z M' + (n.cx - 10) + ',' + (n.cy - 7) + ' l10,8 l10,-8" fill="none" stroke="' + INK + '" stroke-width="1.3"/>');
      const ls = wrap(n.name, 18);
      s.push(lines(ls, n.cx, n.cy + 28 + (ls.length - 1) * 7, 11, INK));
    }
  }
  s.push('</svg>');
  return s.join('\n') + '\n';
}

const models = [{
  key: 'motorcycle_registration',
  file: 'motorcycle-registration',
  title: 'Motorcycle registration and notification (as-is)',
  width: 1440, height: 900,
  rows: { admin: 75, api: 205, apiX: 315, dispatch: 445, dispatchX: 560, consumer: 720, consumerX: 830 },
  pools: [
    { id: 'Pool_Platform', name: 'Motorcycle rental platform', y: 20, h: 600, lanes: [
      { id: 'Lane_Admin', name: 'Administrator', y: 20, h: 110 },
      { id: 'Lane_Api', name: 'API', y: 130, h: 250 },
      { id: 'Lane_Dispatcher', name: 'Event dispatcher', y: 380, h: 240 }] },
    { id: 'Pool_Consumer', name: 'Notification consumer', y: 650, h: 240 }],
  nodes: [
    { id: 'Start_Submit', type: 'start', name: 'Motorcycle to register', pool: 'Pool_Platform', lane: 'Lane_Admin', row: 'admin', col: 0 },
    { id: 'Task_Fill', type: 'user', name: 'Send identifier, year, model and plate', pool: 'Pool_Platform', lane: 'Lane_Admin', row: 'admin', col: 1 },
    { id: 'Task_Validate', type: 'service', name: 'Validate year range and plate format', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 1 },
    { id: 'Gw_Valid', type: 'gateway', name: 'Data valid?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 2 },
    { id: 'End_Invalid', type: 'end', name: 'Rejected: validation errors', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 2 },
    { id: 'Gw_Plate', type: 'gateway', name: 'Plate already registered?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 3 },
    { id: 'End_Plate', type: 'end', name: 'Rejected: plate exists', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 3 },
    { id: 'Task_Save', type: 'service', name: 'Save motorcycle and its event together (up to 3 attempts)', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 4 },
    { id: 'End_Registered', type: 'end', name: 'Motorcycle registered', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 5 },
    { id: 'Start_Waiting', type: 'start', name: 'Event waiting', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatch', col: 4 },
    { id: 'Task_Publish', type: 'send', name: 'Send the oldest waiting event', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatch', col: 5 },
    { id: 'Gw_Published', type: 'gateway', name: 'Confirmed by the broker?', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatch', col: 6 },
    { id: 'End_StillWaiting', type: 'end', name: 'Event keeps its place', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatchX', col: 6 },
    { id: 'Task_MarkSent', type: 'service', name: 'Mark event as sent', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatch', col: 7 },
    { id: 'End_Sent', type: 'end', name: 'Event sent', pool: 'Pool_Platform', lane: 'Lane_Dispatcher', row: 'dispatch', col: 8 },
    { id: 'Start_Event', type: 'start', message: true, name: 'Motorcycle-registered event received', pool: 'Pool_Consumer', row: 'consumer', col: 5 },
    { id: 'Gw_Year', type: 'gateway', name: 'Year is the cutoff year?', pool: 'Pool_Consumer', row: 'consumer', col: 6 },
    { id: 'End_Discarded', type: 'end', name: 'Event discarded', pool: 'Pool_Consumer', row: 'consumerX', col: 6 },
    { id: 'Task_Store', type: 'service', name: 'Store notification for later consultation', pool: 'Pool_Consumer', row: 'consumer', col: 7 },
    { id: 'End_Stored', type: 'end', name: 'Notification stored', pool: 'Pool_Consumer', row: 'consumer', col: 8 }],
  flows: [
    { from: 'Start_Submit', to: 'Task_Fill' }, { from: 'Task_Fill', to: 'Task_Validate' }, { from: 'Task_Validate', to: 'Gw_Valid' },
    { from: 'Gw_Valid', to: 'End_Invalid', label: 'no' }, { from: 'Gw_Valid', to: 'Gw_Plate', label: 'yes' },
    { from: 'Gw_Plate', to: 'End_Plate', label: 'yes' }, { from: 'Gw_Plate', to: 'Task_Save', label: 'no' },
    { from: 'Task_Save', to: 'End_Registered' },
    { from: 'Start_Waiting', to: 'Task_Publish' }, { from: 'Task_Publish', to: 'Gw_Published' },
    { from: 'Gw_Published', to: 'End_StillWaiting', label: 'no' }, { from: 'Gw_Published', to: 'Task_MarkSent', label: 'yes' }, { from: 'Task_MarkSent', to: 'End_Sent' },
    { from: 'Task_Publish', to: 'Start_Event', message: true, label: 'event' },
    { from: 'Start_Event', to: 'Gw_Year' }, { from: 'Gw_Year', to: 'End_Discarded', label: 'no' }, { from: 'Gw_Year', to: 'Task_Store', label: 'yes' }, { from: 'Task_Store', to: 'End_Stored' }],
  notes: [
    { target: 'Task_Fill', x: 410, y: 44, w: 330, divergence: true, text: 'Divergence: there is no authentication today. Any caller can reach the admin endpoints (issue #28).' },
    { target: 'Task_Save', x: 830, y: 284, w: 330, text: 'Stored together or not at all. The broker takes no part in the registration: it may be stopped.' },
    { target: 'Start_Waiting', x: 100, y: 414, w: 380, text: 'Runs in the worker, which looks for waiting events every second. Where no worker runs, the events wait.' },
    { target: 'End_StillWaiting', x: 1130, y: 530, w: 290, text: 'Tried again after a wait that doubles up to a minute. The events after it wait too.' },
    { target: 'Gw_Year', x: 620, y: 800, w: 250, text: 'The cutoff year is a setting (2024 when absent). The same event is stored once.' },
    { target: 'Task_Store', x: 1130, y: 800, w: 290, text: 'A failure that can pass (database out): tried again without limit, and the other events wait. Any other: 3 attempts, then a dead-letter queue.' }]
}, {
  key: 'driver_signup',
  file: 'driver-signup',
  title: 'Driver sign-up and licence photo (as-is)',
  width: 1590, height: 400,
  rows: { driver: 75, api: 205, apiX: 315 },
  pools: [{ id: 'Pool_Platform', name: 'Motorcycle rental platform', y: 20, h: 360, lanes: [
    { id: 'Lane_Driver', name: 'Driver', y: 20, h: 110 },
    { id: 'Lane_Api', name: 'API', y: 130, h: 250 }] }],
  nodes: [
    { id: 'Start_Signup', type: 'start', name: 'Driver wants to rent', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 0 },
    { id: 'Task_SendData', type: 'user', name: 'Send name, CNPJ, birth date, licence number and type', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 1 },
    { id: 'Task_ValidateDriver', type: 'service', name: 'Validate driver data', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 1 },
    { id: 'Gw_DriverValid', type: 'gateway', name: 'Data valid?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 2 },
    { id: 'End_DriverInvalid', type: 'end', name: 'Rejected: validation errors', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 2 },
    { id: 'Gw_Duplicate', type: 'gateway', name: 'Person, CNPJ or licence already registered?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 3 },
    { id: 'End_Duplicate', type: 'end', name: 'Rejected: already registered', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 3 },
    { id: 'Task_SaveDriver', type: 'service', name: 'Save driver', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 4 },
    { id: 'Task_SendPhoto', type: 'user', name: 'Send licence photo', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 6 },
    { id: 'Gw_Format', type: 'gateway', name: 'File present and PNG, BMP or JPEG?', labelLeft: true, pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 6 },
    { id: 'End_Format', type: 'end', name: 'Rejected: file missing or wrong format', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 6 },
    { id: 'Task_StoreFile', type: 'service', name: 'Store file in file storage', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 7 },
    { id: 'Task_SaveRef', type: 'service', name: 'Save file reference on the driver', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 8 },
    { id: 'End_SignupDone', type: 'end', name: 'Registration complete', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 9 }],
  flows: [
    { from: 'Start_Signup', to: 'Task_SendData' }, { from: 'Task_SendData', to: 'Task_ValidateDriver' }, { from: 'Task_ValidateDriver', to: 'Gw_DriverValid' },
    { from: 'Gw_DriverValid', to: 'End_DriverInvalid', label: 'no' }, { from: 'Gw_DriverValid', to: 'Gw_Duplicate', label: 'yes' },
    { from: 'Gw_Duplicate', to: 'End_Duplicate', label: 'yes' }, { from: 'Gw_Duplicate', to: 'Task_SaveDriver', label: 'no' },
    { from: 'Task_SaveDriver', to: 'Task_SendPhoto', vfirst: true }, { from: 'Task_SendPhoto', to: 'Gw_Format' },
    { from: 'Gw_Format', to: 'End_Format', label: 'no' }, { from: 'Gw_Format', to: 'Task_StoreFile', label: 'yes' },
    { from: 'Task_StoreFile', to: 'Task_SaveRef' }, { from: 'Task_SaveRef', to: 'End_SignupDone' }],
  notes: [
    { target: 'Task_SendPhoto', x: 1140, y: 44, w: 360, text: 'Rule: the driver is the person who signed in, and sends a photo only for their own record (issue #29).' },
    { target: 'Task_ValidateDriver', x: 80, y: 284, w: 280, text: 'Rules: name with 3 or more characters, CNPJ with 14 digits, 18 years or older, licence with 11 digits, type A, B or AB.' },
    { target: 'Task_SaveDriver', x: 670, y: 284, w: 250, text: 'A driver with licence type B can register but cannot rent.' },
    { target: 'Task_StoreFile', x: 1120, y: 284, w: 400, text: 'The name and the content have to be of the same format. The server makes the file name (#158). A photo that takes the place of another removes it after the save (#24).' }]
}, {
  key: 'rental_start',
  file: 'rental-start',
  title: 'Starting a rental (as-is)',
  width: 1590, height: 400,
  rows: { driver: 75, api: 205, apiX: 315 },
  pools: [{ id: 'Pool_Platform', name: 'Motorcycle rental platform', y: 20, h: 360, lanes: [
    { id: 'Lane_Driver', name: 'Driver', y: 20, h: 110 },
    { id: 'Lane_Api', name: 'API', y: 130, h: 250 }] }],
  nodes: [
    { id: 'Start_Rent', type: 'start', name: 'Driver wants a motorcycle', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 0 },
    { id: 'Task_Choose', type: 'user', name: 'Choose motorcycle and plan', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 1 },
    { id: 'Task_ValidateRental', type: 'service', name: 'Validate plan', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 1 },
    { id: 'Gw_RentalValid', type: 'gateway', name: 'Data valid?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 2 },
    { id: 'End_RentalInvalid', type: 'end', name: 'Rejected: validation errors', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 2 },
    { id: 'Gw_DriverFound', type: 'gateway', name: 'Registered as a driver?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 3 },
    { id: 'End_NoDriver', type: 'end', name: 'Rejected: register as a driver first', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 3 },
    { id: 'Gw_Licence', type: 'gateway', name: 'Licence type A or AB?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 4 },
    { id: 'End_Licence', type: 'end', name: 'Rejected: licence type not allowed', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 4 },
    { id: 'Gw_HasRental', type: 'gateway', name: 'Driver has an active rental?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 5 },
    { id: 'End_HasRental', type: 'end', name: 'Rejected: active rental exists', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 5 },
    { id: 'Gw_Photo', type: 'gateway', name: 'Licence photo received?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 6 },
    { id: 'End_NoPhoto', type: 'end', name: 'Rejected: send the licence photo first', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 6 },
    { id: 'Gw_Available', type: 'gateway', name: 'Motorcycle found and available?', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 7 },
    { id: 'End_Unavailable', type: 'end', name: 'Rejected: not found or not available', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'apiX', col: 7 },
    { id: 'Task_Create', type: 'service', name: 'Create rental: daily rate, expected end, total', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 8 },
    { id: 'End_Active', type: 'end', name: 'Rental active', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'api', col: 9 }],
  flows: [
    { from: 'Start_Rent', to: 'Task_Choose' }, { from: 'Task_Choose', to: 'Task_ValidateRental' }, { from: 'Task_ValidateRental', to: 'Gw_RentalValid' },
    { from: 'Gw_RentalValid', to: 'End_RentalInvalid', label: 'no' }, { from: 'Gw_RentalValid', to: 'Gw_DriverFound', label: 'yes' },
    { from: 'Gw_DriverFound', to: 'End_NoDriver', label: 'no' }, { from: 'Gw_DriverFound', to: 'Gw_Licence', label: 'yes' },
    { from: 'Gw_Licence', to: 'End_Licence', label: 'no' }, { from: 'Gw_Licence', to: 'Gw_HasRental', label: 'yes' },
    { from: 'Gw_HasRental', to: 'End_HasRental', label: 'yes' }, { from: 'Gw_HasRental', to: 'Gw_Photo', label: 'no' },
    { from: 'Gw_Photo', to: 'End_NoPhoto', label: 'no' }, { from: 'Gw_Photo', to: 'Gw_Available', label: 'yes' },
    { from: 'Gw_Available', to: 'End_Unavailable', label: 'no' }, { from: 'Gw_Available', to: 'Task_Create', label: 'yes' },
    { from: 'Task_Create', to: 'End_Active' }],
  notes: [
    { target: 'Task_Choose', x: 400, y: 44, w: 300, text: 'Rule: the driver is the person who signed in. An id sent in the request is ignored (issue #29).' },
    { target: 'Task_ValidateRental', x: 80, y: 284, w: 280, text: 'The rental starts on the day after it is created; the client does not choose the date.' },
    { target: 'Task_Create', x: 1280, y: 284, w: 290, text: 'Daily rates: 7 days R$30, 15 days R$28, 30 days R$22, 45 days R$20, 50 days R$18.' }]
}, {
  key: 'rental_return',
  file: 'rental-return',
  title: 'Returning a motorcycle (as-is)',
  width: 1140, height: 470,
  rows: { driver: 75, early: 185, same: 285, late: 385 },
  pools: [{ id: 'Pool_Platform', name: 'Motorcycle rental platform', y: 20, h: 430, lanes: [
    { id: 'Lane_Driver', name: 'Driver', y: 20, h: 110 },
    { id: 'Lane_Api', name: 'API', y: 130, h: 320 }] }],
  nodes: [
    { id: 'Start_Return', type: 'start', name: 'Driver returns the motorcycle', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 0 },
    { id: 'Task_Inform', type: 'user', name: 'Inform the return date', pool: 'Pool_Platform', lane: 'Lane_Driver', row: 'driver', col: 1 },
    { id: 'Gw_RentalActive', type: 'gateway', name: 'Rental found and active?', labelLeft: true, pool: 'Pool_Platform', lane: 'Lane_Api', row: 'same', col: 1 },
    { id: 'End_NotActive', type: 'end', name: 'Rejected: not found or not active', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'late', col: 1 },
    { id: 'Gw_Compare', type: 'gateway', name: 'Return date against expected end?', labelLeft: true, pool: 'Pool_Platform', lane: 'Lane_Api', row: 'same', col: 2 },
    { id: 'Task_Early', type: 'service', name: 'Charge days used plus penalty on unused days', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'early', col: 3 },
    { id: 'Task_Same', type: 'service', name: 'Charge the plan total', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'same', col: 3 },
    { id: 'Task_Late', type: 'service', name: 'Charge plan total plus R$50 per extra day', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'late', col: 3 },
    { id: 'Task_Complete', type: 'service', name: 'Mark rental as completed', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'same', col: 4 },
    { id: 'End_Completed', type: 'end', name: 'Rental completed, motorcycle available', pool: 'Pool_Platform', lane: 'Lane_Api', row: 'same', col: 5 }],
  flows: [
    { from: 'Start_Return', to: 'Task_Inform' }, { from: 'Task_Inform', to: 'Gw_RentalActive' },
    { from: 'Gw_RentalActive', to: 'End_NotActive', label: 'no' }, { from: 'Gw_RentalActive', to: 'Gw_Compare', label: 'yes' },
    { from: 'Gw_Compare', to: 'Task_Early', label: 'earlier', vfirst: true }, { from: 'Gw_Compare', to: 'Task_Same', label: 'same day' }, { from: 'Gw_Compare', to: 'Task_Late', label: 'later', vfirst: true },
    { from: 'Task_Early', to: 'Task_Complete' }, { from: 'Task_Same', to: 'Task_Complete' }, { from: 'Task_Late', to: 'Task_Complete' },
    { from: 'Task_Complete', to: 'End_Completed' }],
  notes: [
    { target: 'Task_Inform', x: 380, y: 44, w: 340, text: 'The driver can simulate the return any number of times first: the same calculation runs and nothing is saved.' },
    { target: 'Task_Early', x: 760, y: 44, w: 340, text: 'Penalty on unused days: 20% on the 7-day plan, 40% on the 15-day plan, none on the 30, 45 and 50-day plans. The first day counts as one day used.' },
    { target: 'Gw_RentalActive', x: 96, y: 336, w: 140, h: 90, text: 'A return date before the start, before today or after the last day accepted is refused.' },
    { target: 'Task_Complete', x: 810, y: 356, w: 310, divergence: true, text: 'Divergence: no flow leads to the cancelled status.' }]
}];

for (const m of models) {
  const L = layout(m);
  writeFileSync(join(OUT, m.file + '.bpmn'), toBpmn(m, L));
  writeFileSync(join(OUT, m.file + '.svg'), toSvg(m, L));
  console.log('built', m.file);
}

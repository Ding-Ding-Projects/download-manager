// Renderer: target cards, the deployment form, live progress and the instance manager.
const api = window.deployAssistant;
const $ = (selector) => document.querySelector(selector);
const $$ = (selector) => [...document.querySelectorAll(selector)];

const state = { target: null, logs: [], started: 0, timer: null, last: null, instances: [], health: {}, search: null, removeId: null };

const STEPS = {
  docker: ['Check Docker', 'Build image', 'Start container', 'Health check'],
  ssh: ['Connect', 'Upload agent', 'Install service', 'Health check'],
  windows: ['Administrator prompt', 'Install service', 'Health check']
};
const TITLES = { docker: 'Container on this PC', ssh: 'Ubuntu or Debian over SSH', windows: 'Windows service on this PC' };

function toast(message) {
  const box = $('#toast');
  box.textContent = message;
  box.hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => { box.hidden = true; }, 4500);
}

function show(view) {
  $$('.view').forEach((section) => { section.hidden = section.id !== `view-${view}`; });
  $$('.nav').forEach((button) => button.classList.toggle('active', button.dataset.view === view || (view !== 'instances' && view !== 'about' && button.dataset.view === 'deploy')));
  if (view === 'instances') loadInstances(true);
}

// ---- Search ----------------------------------------------------------------------------------------

function matcher() {
  const text = $('#search').value.trim();
  const regex = $('#regex').getAttribute('aria-pressed') === 'true';
  $('#search-error').hidden = true;
  if (!text) return () => true;
  if (regex) {
    try {
      const pattern = new RegExp(text, 'i');
      return (value) => pattern.test(value);
    } catch (error) {
      $('#search-error').textContent = error.message;
      $('#search-error').hidden = false;
      return () => true;
    }
  }
  const lower = text.toLowerCase();
  return (value) => value.toLowerCase().includes(lower);
}

function applySearch() {
  state.search = matcher();
  let shown = 0;
  for (const card of $$('.target')) {
    const visible = state.search(`${card.textContent} ${card.dataset.words}`);
    card.hidden = !visible;
    if (visible) shown++;
  }
  $('#targets-empty').hidden = shown > 0;
  renderInstances();
}

// ---- Deploy form -----------------------------------------------------------------------------------

async function openForm(target) {
  state.target = target;
  $('#form-title').textContent = TITLES[target];
  $$('.ssh-only').forEach((element) => { element.hidden = target !== 'ssh'; });
  $$('.not-windows').forEach((element) => { element.hidden = target === 'windows'; });
  $('#form').nordvpn.checked = false;
  $$('.nordvpn-only').forEach((element) => { element.hidden = true; });
  $('#form').token.value = await api.newToken();
  $('#form').token.type = 'password';
  $('#show-token').textContent = 'Show';
  $('#form-error').hidden = true;
  $('#ssh-state').textContent = '';
  show('form');
  checkPort();
  $('#form').name.focus();
}

async function checkPort() {
  const port = Number($('#form').port.value);
  const label = $('#port-state');
  if (state.target === 'ssh') { label.textContent = 'Checked on the remote machine when the service starts.'; return; }
  if (!(port >= 1024 && port <= 65535)) { label.textContent = 'Use a port from 1024 to 65535.'; return; }
  label.textContent = (await api.portFree(port)) ? `Port ${port} is free on this PC.` : `Port ${port} is in use on this PC; choose another.`;
}

function formOptions() {
  const form = $('#form');
  const data = Object.fromEntries(new FormData(form).entries());
  data.nordvpn = form.nordvpn.checked;
  return data;
}

function formProblem(options) {
  if (!/^[a-z0-9][a-z0-9-]{1,30}$/.test(options.name)) return 'The name takes 2 to 31 lowercase letters, digits and dashes.';
  const port = Number(options.port);
  if (!(port >= 1024 && port <= 65535)) return 'Use a port from 1024 to 65535.';
  if (state.target === 'ssh') {
    if (!options.host) return 'Enter the machine\'s host name or address.';
    if (!options.user) return 'Enter the SSH user.';
    if (!options.password && !options.keyFile) return 'Give a password or choose an SSH key.';
  }
  if (options.nordvpn && state.target === 'docker' && !options.nordvpnToken) return 'Enter the NordVPN access token, or turn NordVPN off.';
  return null;
}

async function submit(event) {
  event.preventDefault();
  const options = formOptions();
  const problem = formProblem(options);
  if (problem) {
    $('#form-error').textContent = problem;
    $('#form-error').hidden = false;
    return;
  }
  startProgress(state.target);
  try {
    const instance = await api.deploy(state.target, options);
    finishProgress(instance);
  } catch (error) {
    failProgress(error.message.replace(/^Error invoking remote method '[^']+': (Error: )?/, ''));
  }
}

// ---- Progress --------------------------------------------------------------------------------------

function startProgress(target) {
  state.logs = [];
  state.started = Date.now();
  $('#console').textContent = '';
  $('#done').hidden = true;
  $('#failed').hidden = true;
  $('#cancel').hidden = false;
  $('#add-hint').hidden = true;
  $('#progress-title').textContent = `Deploying to ${TITLES[target].toLowerCase()}…`;
  $('#steps').innerHTML = STEPS[target].map((name, index) => `<li class="${index === 0 ? 'active' : ''}">${index + 1}. ${name}</li>`).join('');
  clearInterval(state.timer);
  state.timer = setInterval(() => {
    const seconds = Math.floor((Date.now() - state.started) / 1000);
    $('#elapsed').textContent = `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  }, 500);
  show('progress');
}

function markStep(line) {
  const match = /^Step (\d+) of \d+/.exec(line);
  if (!match) return;
  const current = Number(match[1]) - 1;
  $$('#steps li').forEach((item, index) => {
    item.classList.toggle('done', index < current);
    item.classList.toggle('active', index === current);
  });
}

// ---- Installation result moment ------------------------------------------------------------------

function celebrate(success, title, detail) {
  const box = $('#celebrate');
  box.classList.toggle('failed', !success);
  $('#celebrate-glyph').textContent = success ? '✓' : '!';
  $('#celebrate-title').textContent = title;
  $('#celebrate-detail').textContent = detail;
  box.hidden = false;
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (success && !reduced) burst();
  const close = () => {
    box.hidden = true;
    document.removeEventListener('keydown', close, true);
    box.removeEventListener('click', close);
  };
  document.addEventListener('keydown', close, true);
  box.addEventListener('click', close);
  if (success) setTimeout(close, 4500);
}

function burst() {
  const canvas = $('#confetti');
  const context = canvas.getContext('2d');
  canvas.width = innerWidth;
  canvas.height = innerHeight;
  const colours = ['#2DD4BF', '#38BDF8', '#F59E0B', '#FB7185', '#4ADE80', '#A78BFA'];
  const pieces = Array.from({ length: 160 }, () => {
    const angle = Math.random() * Math.PI * 2;
    const speed = 6 + Math.random() * 12;
    return { x: canvas.width / 2, y: canvas.height / 2, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed - 6, w: 6 + Math.random() * 8, h: 10 + Math.random() * 12,
      spin: Math.random() * 360, vs: (Math.random() - 0.5) * 20, colour: colours[Math.floor(Math.random() * colours.length)], life: 1 };
  });
  const step = () => {
    context.clearRect(0, 0, canvas.width, canvas.height);
    let alive = false;
    for (const piece of pieces) {
      piece.vy += 0.35;
      piece.vx *= 0.99;
      piece.x += piece.vx;
      piece.y += piece.vy;
      piece.spin += piece.vs;
      piece.life -= 0.008;
      if (piece.life <= 0 || piece.y > canvas.height + 40) continue;
      alive = true;
      context.save();
      context.globalAlpha = Math.max(0, piece.life);
      context.translate(piece.x, piece.y);
      context.rotate((piece.spin * Math.PI) / 180);
      context.fillStyle = piece.colour;
      context.fillRect(-piece.w / 2, -piece.h / 2, piece.w, piece.h);
      context.restore();
    }
    if (alive && !$('#celebrate').hidden) requestAnimationFrame(step);
    else context.clearRect(0, 0, canvas.width, canvas.height);
  };
  requestAnimationFrame(step);
}

function finishProgress(instance) {
  clearInterval(state.timer);
  celebrate(true, `${instance.name} is running`, `It answered its health check at ${instance.url}.`);
  state.last = instance;
  $$('#steps li').forEach((item) => { item.classList.remove('active'); item.classList.add('done'); });
  $('#progress-title').textContent = 'Deployed';
  $('#cancel').hidden = true;
  $('#done').hidden = false;
  $('#done-link').textContent = instance.url;
  $('#done-link').href = instance.url;
  loadInstances(false);
}

function failProgress(reason) {
  clearInterval(state.timer);
  celebrate(false, 'The download machine was not installed', reason);
  const active = $('#steps li.active');
  if (active) { active.classList.remove('active'); active.classList.add('failed'); }
  $('#progress-title').textContent = 'Not deployed';
  $('#cancel').hidden = true;
  $('#failed').hidden = false;
  $('#failed-reason').textContent = reason;
}

api.onLog(({ at, line }) => {
  state.logs.push(`${at.slice(11, 19)}  ${line}`);
  markStep(line);
  const consoleBox = $('#console');
  const nearBottom = consoleBox.scrollHeight - consoleBox.scrollTop - consoleBox.clientHeight < 40;
  consoleBox.textContent = state.logs.slice(-2000).join('\n');
  if (nearBottom) consoleBox.scrollTop = consoleBox.scrollHeight;
  if (!$('#instance-log').hidden) $('#instance-log').textContent += `${line}\n`;
});

// ---- Instances -------------------------------------------------------------------------------------

async function loadInstances(checkHealth) {
  state.instances = await api.instances();
  $('#instance-count').textContent = state.instances.length;
  renderInstances();
  if (checkHealth) {
    for (const result of await api.health()) state.health[result.id] = result;
    renderInstances();
  }
}

function where(instance) {
  return instance.target === 'docker' ? 'Container on this PC' : instance.target === 'ssh' ? `SSH ${instance.user}@${instance.host}` : 'Windows service on this PC';
}

function escapeHtml(value) {
  return String(value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

function renderInstances() {
  const search = state.search || (() => true);
  const rows = state.instances.filter((instance) => search(`${instance.name} ${where(instance)} ${instance.url}`));
  $('#instances-empty').hidden = rows.length > 0;
  $('#instances-empty').textContent = state.instances.length ? 'No instance matches the search.' : 'No instances yet. Deploy one from Deploy.';
  $('#instances').innerHTML = rows.map((instance) => {
    const health = state.health[instance.id];
    const dot = health ? (health.healthy ? 'ok' : 'bad') : '';
    const healthText = health ? `${health.healthy ? 'Answering' : escapeHtml(health.detail)} · checked ${new Date(health.checkedAt).toLocaleTimeString()}` : 'Not checked yet';
    const local = instance.target === 'docker';
    return `<tr data-id="${instance.id}">
      <td><strong>${escapeHtml(instance.name)}</strong></td>
      <td>${escapeHtml(where(instance))}</td>
      <td><span class="dot ${dot}"></span>${healthText}</td>
      <td><a href="#" data-act="open">${escapeHtml(instance.url)}</a></td>
      <td class="actions row">
        ${local ? '<button class="ghost" data-act="start">Start</button><button class="ghost" data-act="stop">Stop</button><button class="ghost" data-act="restart">Restart</button><button class="ghost" data-act="logs">Logs</button>' : ''}
        <button class="ghost" data-act="copyLink">Copy link</button><button class="ghost" data-act="copyToken">Copy token</button>
        <button class="ghost" data-act="${local ? 'remove' : 'forget'}">${local ? 'Remove' : 'Forget'}</button>
      </td></tr>`;
  }).join('');
}

async function instanceAction(id, act) {
  const instance = state.instances.find((item) => item.id === id);
  if (!instance) return;
  if (act === 'remove' || act === 'forget') {
    state.removeId = id;
    state.removeAct = act;
    $('#confirm-title').textContent = act === 'remove' ? `Remove ${instance.name}?` : `Forget ${instance.name}?`;
    $('#confirm-text').textContent = act === 'remove'
      ? `The container ${instance.container} and its data volume are deleted from this PC.`
      : 'The instance leaves this list. The service keeps running on that machine; remove it there if you no longer need it.';
    $('#confirm-key').checked = false;
    $('#confirm-ok').disabled = true;
    $('#confirm').hidden = false;
    $('#confirm-key').focus();
    return;
  }
  try {
    if (act === 'logs') { $('#instance-log').hidden = false; $('#instance-log').textContent = ''; }
    await api.action(id, act);
    if (act === 'copyLink') toast('Address copied.');
    else if (act === 'copyToken') toast('Token copied.');
    else if (act !== 'open' && act !== 'logs') { toast(`${instance.name}: ${act} done.`); loadInstances(true); }
  } catch (error) {
    toast(error.message.replace(/^Error invoking remote method '[^']+': (Error: )?/, ''));
  }
}

// ---- Wiring ----------------------------------------------------------------------------------------

$$('[data-window]').forEach((button) => button.addEventListener('click', () => api.windowControl(button.dataset.window)));
document.addEventListener('click', (event) => {
  const viewButton = event.target.closest('[data-view]');
  if (viewButton) show(viewButton.dataset.view);
  const open = event.target.closest('[data-open]');
  if (open) openForm(open.dataset.open);
  const act = event.target.closest('[data-act]');
  if (act) {
    event.preventDefault();
    instanceAction(act.closest('tr').dataset.id, act.dataset.act);
  }
});
$('#search').addEventListener('input', applySearch);
$('#regex').addEventListener('click', () => {
  const pressed = $('#regex').getAttribute('aria-pressed') === 'true';
  $('#regex').setAttribute('aria-pressed', String(!pressed));
  applySearch();
});
$('#form').addEventListener('submit', submit);
$('#form').port.addEventListener('change', checkPort);
$('#form').nordvpn.addEventListener('change', () => {
  $$('.nordvpn-only').forEach((element) => { element.hidden = !$('#form').nordvpn.checked || state.target !== 'docker'; });
});
$('#show-token').addEventListener('click', () => {
  const field = $('#form').token;
  field.type = field.type === 'password' ? 'text' : 'password';
  $('#show-token').textContent = field.type === 'password' ? 'Show' : 'Hide';
});
$('#new-token').addEventListener('click', async () => { $('#form').token.value = await api.newToken(); toast('New token made.'); });
$('#pick-key').addEventListener('click', async () => { const file = await api.pickKey(); if (file) $('#form').keyFile.value = file; });
$('#test-ssh').addEventListener('click', async () => {
  const label = $('#ssh-state');
  label.className = 'state';
  label.textContent = 'Connecting…';
  try {
    const result = await api.testSsh(formOptions());
    label.className = `state ${result.systemd ? 'ok' : 'warn'}`;
    label.textContent = `${result.system} · ${result.systemd ? 'systemd' : 'no systemd'} · sudo ${result.sudo}`;
  } catch (error) {
    label.className = 'state warn';
    label.textContent = error.message.replace(/^Error invoking remote method '[^']+': (Error: )?/, '');
  }
});
$('#cancel').addEventListener('click', () => api.cancel());
$('#copy-log').addEventListener('click', () => navigator.clipboard.writeText(state.logs.join('\n')).then(() => toast('Log copied.')));
$('#copy-token').addEventListener('click', () => state.last && api.action(state.last.id, 'copyToken').then(() => toast('Token copied.')));
$('#add-to-app').addEventListener('click', async () => {
  if (!state.last) return;
  await api.addToApp(state.last.id);
  $('#add-hint').hidden = false;
});
$('#done-link').addEventListener('click', (event) => { event.preventDefault(); if (state.last) api.action(state.last.id, 'open'); });
$('#refresh').addEventListener('click', () => loadInstances(true));
$('#confirm-key').addEventListener('change', () => { $('#confirm-ok').disabled = !$('#confirm-key').checked; });
$('#confirm-cancel').addEventListener('click', () => { $('#confirm').hidden = true; });
$('#confirm-ok').addEventListener('click', async () => {
  $('#confirm').hidden = true;
  try {
    await api.action(state.removeId, state.removeAct);
    toast('Done.');
  } catch (error) {
    toast(error.message.replace(/^Error invoking remote method '[^']+': (Error: )?/, ''));
  }
  loadInstances(true);
});
document.addEventListener('keydown', (event) => {
  if (event.ctrlKey && event.shiftKey && event.key.toLowerCase() === 'f') { event.preventDefault(); $('#search').focus(); }
  if (event.key === 'Escape' && !$('#confirm').hidden) $('#confirm').hidden = true;
});

(async () => {
  const info = await api.info();
  const docker = await api.docker();
  const dockerChip = $('#docker-chip');
  dockerChip.className = `state ${docker ? 'ok' : 'warn'}`;
  dockerChip.textContent = docker ? `Docker ${docker} found` : 'Docker not running';
  $('#linux-chip').className = `state ${info.agents.linux ? 'ok' : 'warn'}`;
  $('#linux-chip').textContent = info.agents.linux ? 'Linux agent bundled' : 'Linux agent not bundled in this build';
  $('#windows-chip').className = `state ${info.agents.windows && info.platform === 'win32' ? 'ok' : 'warn'}`;
  $('#windows-chip').textContent = info.platform !== 'win32' ? 'Needs Windows' : info.agents.windows ? 'Windows agent bundled' : 'Windows agent not bundled in this build';
  $('#source-line').textContent = info.source ? `Source ${info.source.commit.slice(0, 7)} · ${info.source.files} files · sha256 ${info.source.sha256.slice(0, 12)}` : 'Development run: no bundled source';
  $('#about').innerHTML = `<p>Version ${escapeHtml(info.version)}</p><p>${info.source ? `Carries the agent source from commit ${escapeHtml(info.source.commit)} (${info.source.files} files, SHA-256 ${escapeHtml(info.source.sha256)}).` : 'This run has no bundled source.'}</p><p>Instances are recorded on this PC only. The app never adopts containers or services it did not create.</p>`;
  loadInstances(false);
})();

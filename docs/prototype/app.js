// Draws the state named in the address and follows the buttons. No amount, rule or refusal is here: they are fixed
// text of states.js. Nothing from the address or from a field is written in the page.
const $ = (selector) => document.querySelector(selector);
const main = $('main');
const pickScreen = $('#pick-screen');
const pickState = $('#pick-state');

let timer;
let coming = null; // what follows by itself after the state that was asked for: { at, then: [names] }

/** Goes to a state. `then` are the ones that come after it by themselves, in order. */
function go(name, then = [], replace = false) {
  coming = { at: name, then };
  if (replace) location.replace(`#${name}`);
  else location.hash = name;
}

const options = (names, chosen) => names.map((name) => new Option(name, name, false, name === chosen));
const statesOf = (screen) => Object.keys(STATES).filter((name) => STATES[name].screen === screen);

function draw() {
  clearTimeout(timer); // any change of address cancels the wait
  const name = location.hash.slice(1);
  const state = Object.hasOwn(STATES, name) ? STATES[name] : null;
  const then = coming?.at === name ? coming.then : [];
  coming = null;

  $('#frame').className = state ? state.role : 'wide';
  if (state) Object.assign(main.dataset, { state: name, kind: state.kind });
  else { delete main.dataset.state; delete main.dataset.kind; }
  document.title = `${state ? name : 'All screens'} | Prototype`;
  $('#day').textContent = state ? `Day of the scene: ${state.day}` : '';
  main.innerHTML = state ? state.render() : name ? UNKNOWN : indexPage();
  $('#menu').innerHTML = state ? menuOf(state) : '';
  $('#menu').hidden = !state || !MENUS[state.role];
  $('#notes').innerHTML = state ? notesOf(name, state) : '';
  pickScreen.replaceChildren(new Option('Choose', ''), ...options(Object.keys(SCREENS), state?.screen));
  pickState.replaceChildren(...(state ? options(statesOf(state.screen), name) : [new Option('Choose a screen first', '')]));

  if (then.length) {
    timer = setTimeout(() => go(then[0], then.slice(1), true), state.kind === 'loading' && !state.live ? 1000 : 3000);
  }
}

addEventListener('hashchange', () => {
  const fromBar = $('#bar select:focus');
  draw();
  scrollTo(0, 0);
  if (!fromBar) $('h1').focus(); // who chooses in the lists of the bar stays in them
});
document.addEventListener('click', (event) => {
  const pressed = event.target.closest('[data-go]');
  if (!pressed) return;
  event.preventDefault();
  go(pressed.dataset.go, pressed.dataset.then?.split(' '));
});
document.addEventListener('submit', (event) => event.preventDefault());
document.addEventListener('change', (event) => {
  if (event.target === pickScreen) go(pickScreen.value && statesOf(pickScreen.value)[0]);
  else if (event.target === pickState || event.target.matches('[data-choose]')) go(event.target.value);
});
draw();

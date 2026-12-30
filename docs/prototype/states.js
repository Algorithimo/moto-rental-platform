// The fake data and every state of every screen: the only place where a state exists. The README lists them, and
// docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs compares the two.

// ---- Pieces of a screen ----

const goTo = (go, then) => `data-go="${go}"${then ? ` data-then="${then}"` : ''}`;
const button = (label, go, then, look = 'main') => `<button type="button" class="${look}" ${goTo(go, then)}>${label}</button>`;
const submit = (label, go, then, look = 'main') => `<button type="submit" class="${look}" ${goTo(go, then)}>${label}</button>`; // Enter in a field presses it
const second = (label, go, then) => button(label, go, then, 'second');
const link = (label, go, then) => `<a href="#${go}" ${goTo(go, then)}>${label}</a>`;
const actions = (...items) => `<div class="actions">${items.join('')}</div>`;
const h1 = (text) => `<h1 tabindex="-1">${text}</h1>`;
const message = (look, role, mark, text) => `<div class="message ${look}" role="${role}"><span class="mark" aria-hidden="true">${mark}</span><p>${text}</p></div>`;
const bad = (text) => message('bad', 'alert', '!', text);
const good = (text) => message('good', 'status', '✓', text);
const news = (text) => message('news', 'status', 'i', text);
const busy = (text) => message('busy', 'status', '', text);
const nothing = (text, ...items) => `<div class="nothing"><p>${text}</p>${items.length ? actions(...items) : ''}</div>`;
const plate = (text) => `<span class="plate">${text}</span>`;
const facts = (rows) => `<dl class="facts">${rows.map(([name, value, key]) => `<div${key === 'final' ? ' class="total"' : ''}><dt>${name}</dt><dd${key ? ` data-field="${key}"` : ''}>${value}</dd></div>`).join('')}</dl>`;

const about = (id, hint, error) => [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ');
const field = (id, label, control, { hint, error } = {}) => `<div class="field${error ? ' wrong' : ''}">
  <label for="${id}">${label}</label>${hint ? `<p class="hint" id="${id}-hint">${hint}</p>` : ''}${control}${error ? `<p class="error" id="${id}-error"><span aria-hidden="true">! </span>${error}</p>` : ''}</div>`;
const attributes = (id, { hint, error, off } = {}) => `id="${id}"${about(id, hint, error) ? ` aria-describedby="${about(id, hint, error)}"` : ''}${error ? ' aria-invalid="true"' : ''}${off ? ' disabled' : ''}`;
const text = (id, label, value, more = {}) => field(id, label, `<input type="${more.type ?? 'text'}" autocomplete="off" value="${value}"${more.numeric ? ' inputmode="numeric"' : ''}${more.fixed ? ' readonly' : ''} ${attributes(id, more)}>`, more);

const pager = (page, pages, total, back, next) => `<nav class="pager" aria-label="Pages">
  ${back ? second('Previous', back) : '<button type="button" class="second" disabled>Previous</button>'}
  <p>Page ${page} of ${pages}, ${total} motorcycles</p>
  ${next ? second('Next', next) : '<button type="button" class="second" disabled>Next</button>'}</nav>`;

/** A table that becomes cards on a narrow window; the roles keep it a table for who does not see it. */
const table = (caption, heads, rows, marked) => `<table role="table"><caption>${caption}</caption>
  <thead role="rowgroup"><tr role="row">${heads.map((head) => `<th role="columnheader" scope="col">${head}</th>`).join('')}</tr></thead>
  <tbody role="rowgroup">${rows.map((row, i) => `<tr role="row"${i === marked ? ' class="new"' : ''}>${row.map((cell, k) => `<td role="cell" data-head="${heads[k]}">${cell}</td>`).join('')}</tr>`).join('')}</tbody></table>`;

const FAILED = 'An error occurred while processing your request';

// ---- Fake data ----

const FLEET = [
  ['ABC1D23', 'MOTO-001', 2030, 'Model A'],
  ['BRA2E19', 'MOTO-003', 2029, 'Model B'],
  ['DEF4G56', 'MOTO-004', 2028, 'Model A'],
  ['GHI7J89', 'MOTO-005', 2029, 'Model B'],
  ['JKL1234', 'MOTO-006', 2024, 'Model C'],
  ['MNO5P67', 'MOTO-007', 2024, 'Model C'],
  ['XYZ9K87', 'MOTO-002', 2030, 'Model A'],
];
const REGISTERED = ['PQR2S34', 'MOTO-2024', 2024, 'Model A'];
const bikes = (...plates) => plates.map((name) => FLEET.find((bike) => bike[0] === name));

const NOTIFICATIONS = [
  ['9 June 2030, 16:20', 'MNO5P67', 'MOTO-007', 'Model C', 2024],
  ['7 June 2030, 09:05', 'JKL1234', 'MOTO-006', 'Model C', 2024],
];
const NEW_NOTIFICATION = ['10 June 2030, 12:00', 'PQR2S34', 'MOTO-2024', 'Model A', 2024];

/** Days, a day, in total, early return. */
const PLANS = [
  [7, 'R$ 30.00', 'R$ 210.00', '20% of the unused days'],
  [15, 'R$ 28.00', 'R$ 420.00', '40% of the unused days'],
  [30, 'R$ 22.00', 'R$ 660.00', 'no penalty'],
  [45, 'R$ 20.00', 'R$ 900.00', 'no penalty'],
  [50, 'R$ 18.00', 'R$ 900.00', 'no penalty'],
];

const R1 = [['Plan', '7 days'], ['Starts', '11 June 2030'], ['Expected end', '18 June 2030']];

/** Date, days used, base, penalty, extra days, final, sentence of the API. */
const RETURNS = {
  'return-early': ['14 June 2030', '3', 'R$ 90.00', 'R$ 24.00', 'R$ 0.00', 'R$ 114.00', 'Early return detected. A penalty of R$ 24.00 will be applied.'],
  'return-on-day': ['18 June 2030', '7', 'R$ 210.00', 'R$ 0.00', 'R$ 0.00', 'R$ 210.00', 'Return on expected date. No additional charges.'],
  'return-late': ['20 June 2030', '9', 'R$ 210.00', 'R$ 0.00', 'R$ 100.00', 'R$ 310.00', 'Late return detected. An additional fee of R$ 100.00 will be applied.'],
  'return-start-day': ['11 June 2030', '1', 'R$ 30.00', 'R$ 36.00', 'R$ 0.00', 'R$ 66.00', 'Early return detected. A penalty of R$ 36.00 will be applied.'],
  'return-no-penalty': ['21 June 2030', '10', 'R$ 220.00', 'R$ 0.00', 'R$ 0.00', 'R$ 220.00', 'Early return detected. No penalty will be applied; the days used are charged.'],
};

// ---- Screens, and what is open in all their states ----

const SCREENS = {
  signin: { title: 'Sign in', role: 'both' },
  fleet: { title: 'Motorcycles', role: 'admin' },
  new: { title: 'Register a motorcycle', role: 'admin' },
  notifications: { title: 'Notifications', role: 'admin' },
  signup: { title: 'Sign up as a driver', role: 'driver', open: [['#29', 'What shows that the document belongs to who sends it.']] },
  photo: { title: 'Licence photo', role: 'driver', open: [['#24', 'Whether the photo can be seen again after it is sent. Here it is never shown back.']] },
  registration: { title: 'My registration', role: 'driver', open: [['#29', 'How the screen finds the registration of who signed in.']] },
  available: { title: 'Rent, step 1', role: 'driver' },
  confirm: { title: 'Rent, step 2', role: 'driver' },
  rentals: { title: 'My rentals', role: 'driver' },
  rental: { title: 'One rental', role: 'driver', day: '14 June 2030' },
  return: { title: 'Return', role: 'driver', day: '14 June 2030', open: [['#303', 'Who confirms a return, and what one registered before its day charges. Here the driver confirms.']] },
  payment: { title: 'Payment', role: 'driver', day: '14 June 2030' },
};

const STATES = {};
/** `more`: open (what is not decided, with its issue), decided (by the owner, with the option), planned (what the API does not do yet, with its issue), say (a note about the prototype), day, live. */
function state(name, kind, render, more = {}) {
  const screen = name.split('-')[0];
  const { role, day = '10 June 2030', open = [] } = SCREENS[screen];
  STATES[name] = { screen, kind, role, day, render, ...more, open: [...open, ...(more.open ?? [])] };
}

// ---- signin ----

const signin = (content) => `${h1('Rent a motorcycle by the day')}${content}`;
const signInButton = (label = 'Sign in') => actions(button(label, 'signin-provider'));
const provider = (alert = '') => `<div class="stand-in">${h1('Identity provider')}
  <p>A stand-in of the page of the identity provider, which is not part of this application. The real one asks for the account and its password.</p>${alert}
  ${actions(button('Continue as Admin One', 'signin-loading', 'fleet-list'), button('Continue as Driver One', 'signin-loading', 'signup-form-b'), second('Create an account', 'signin-loading', 'signup-form-b'))}
  <p class="hint">Who creates an account gets the role driver.</p></div>`;

state('signin-start', 'start', () => signin(`<p>Sign in to choose a motorcycle, follow your rentals or manage the fleet.</p>${signInButton()}`));
state('signin-provider', 'start', () => provider());
state('signin-refused', 'error', () => provider(bad('The provider did not accept what was typed')));
state('signin-loading', 'loading', () => signin(`${busy('Signing you in')}${actions('<button type="button" class="main" disabled>Sign in</button>')}`));
state('signin-unavailable', 'error', () => signin(`${bad('Sign-in is unavailable now. Try again later')}${signInButton('Try again')}`), { decided: [['#28', 'A request that reaches the API when it cannot read the keys of the provider is answered 500.']] });
state('signin-ended', 'error', () => signin(`${bad('Your session ended. Sign in again')}${signInButton()}`));
state('signin-forbidden', 'error', () => signin(`${bad('Your account may not open this page')}<p>Sign in with an account that may open it.</p>${signInButton('Sign in with another account')}`));
state('signin-signed-out', 'success', () => signin(`${good('You signed out')}${signInButton('Sign in again')}`));

// ---- fleet ----

const fleet = (content, search = '', top = '') => `<div class="head">${h1('Motorcycles')}${button('Register a motorcycle', 'new-form')}</div>${top}
  <form class="search"><div class="field"><label for="plate-search">Part of the plate</label><input id="plate-search" type="search" autocomplete="off" value="${search}"></div>${submit('Search', 'fleet-filtered', '', 'second')}</form>${content}`;
const fleetRows = (rows, marked) => table('Motorcycles in the order of the plates', ['Plate', 'Identifier', 'Year', 'Model'], rows.map(([name, ...rest]) => [plate(name), ...rest]), marked);
const searchNote = { say: 'What is typed is not read: "Search" always shows the result of "abc".' };

state('fleet-loading', 'loading', () => fleet(busy('Loading the motorcycles')));
state('fleet-list', 'success', () => fleet(fleetRows(FLEET.slice(0, 5)) + pager(1, 2, 7, null, 'fleet-page-2')), searchNote);
state('fleet-page-2', 'success', () => fleet(fleetRows(FLEET.slice(5)) + pager(2, 2, 7, 'fleet-list', null)), searchNote);
state('fleet-filtered', 'success', () => fleet(`${fleetRows(bikes('ABC1D23'))}<div class="pager"><p>1 motorcycle</p>${second('Clear the search', 'fleet-loading', 'fleet-list')}</div>`, 'abc'), searchNote);
state('fleet-empty', 'empty', () => fleet(nothing('No motorcycle registered yet')));
state('fleet-no-match', 'empty', () => fleet(nothing('No plate has “zzz”', second('Clear the search', 'fleet-loading', 'fleet-list')), 'zzz'));
state('fleet-error', 'error', () => fleet(bad(FAILED) + actions(button('Try again', 'fleet-loading', 'fleet-list'))));
state('fleet-registered', 'success', () => fleet(
  fleetRows([FLEET[5], REGISTERED, FLEET[6]], 1) + pager(2, 2, 8, 'fleet-list', null), '',
  good(`Motorcycle PQR2S34 registered. ${link('See the notifications', 'notifications-list', 'notifications-new')}`)));

// ---- new ----

const newForm = ({ values = ['MOTO-2024', '2024', 'Model A', 'PQR2S34'], errors = [], off, top = '' } = {}) => `${h1('Register a motorcycle')}${top}<form class="narrow">
  ${text('identifier', 'Identifier', values[0], { error: errors[0], off })}
  ${text('year', 'Year', values[1], { error: errors[1], off, numeric: true })}
  ${text('model', 'Model', values[2], { error: errors[2], off })}
  ${text('plate', 'Plate', values[3], { error: errors[3], off, hint: 'ABC1234 or ABC1D23; kept in capitals' })}
  ${actions(off ? '<button type="button" class="main" disabled>Register</button>' : submit('Register', 'new-loading', 'fleet-registered'), off ? '' : second('Cancel', 'fleet-list'))}</form>`;

state('new-form', 'start', () => newForm());
state('new-loading', 'loading', () => newForm({ off: true, top: busy('Registering') }));
state('new-fields', 'error', () => newForm({
  values: ['', '2032', '', 'PQR-234'], top: bad('Correct the 4 fields below. Nothing was registered'),
  errors: ['Identifier is required', 'Year must be between 1900 and 2031', 'Model is required', 'Plate must be in format ABC1234 or ABC1D23'],
}));
state('new-plate-exists', 'error', () => newForm({ values: ['MOTO-2024', '2024', 'Model A', 'ABC1D23'], top: bad('Plate already exists') }));
state('new-no-answer', 'error', () => newForm({ top: bad(`No answer arrived. The motorcycle may have been registered: look for its plate before sending again. ${link('Open the list', 'fleet-loading', 'fleet-list')}`) }));

// ---- notifications ----

const notifications = (content) => `${h1('Notifications')}<p>One is stored when a motorcycle of 2024 is registered.</p>${content}`;
const notificationRows = (rows, marked) => table('Newest first', ['Stored at', 'Plate', 'Identifier', 'Model', 'Year'], rows.map((row) => row.with(1, plate(row[1]))), marked);

state('notifications-loading', 'loading', () => notifications(busy('Loading the notifications')));
state('notifications-list', 'success', () => notifications(notificationRows(NOTIFICATIONS)), { say: 'Reached from a registration, the new notification appears by itself after 3 seconds.' });
state('notifications-new', 'success', () => notifications(good('1 new notification') + notificationRows([NEW_NOTIFICATION, ...NOTIFICATIONS], 0)));
state('notifications-empty', 'empty', () => `${h1('Notifications')}${nothing('No notification yet. One is stored when a motorcycle of 2024 is registered', second('Register a motorcycle', 'new-form'))}`);
state('notifications-reconnecting', 'error', () => notifications(bad('Live updates stopped. Reconnecting') + notificationRows(NOTIFICATIONS)));
state('notifications-error', 'error', () => notifications(bad(FAILED) + actions(button('Try again', 'notifications-loading', 'notifications-list'))));

// ---- signup ----

const drawnWithA = { decided: [['PA-92, option B', 'Drawn with the identifier of option A. The real screen does not have that field.']] };
const CATEGORIES = ['A', 'B', 'AB'];
const DRIVER = ['DRV-001', 'Driver One', '12.345.678/0001-95', '1990-05-15', '123.456.789-01', 'A'];
const signup = ({ values = DRIVER, errors = [], off, top = '', b } = {}) => `${h1('Sign up as a driver')}${top || '<p>Two steps: your data, and then a photo of your licence.</p>'}<form>
  ${b ? '' : text('identifier', 'Identifier', values[0], { error: errors[0], off, hint: 'A code you choose, such as DRV-001' })}
  ${text('name', 'Full name', values[1], { error: errors[1], off })}
  ${text('cnpj', 'Company number (CNPJ)', values[2], { error: errors[2], off, numeric: true })}
  ${text('birth', 'Birth date', values[3], { error: errors[3], off, type: 'date' })}
  ${text('cnh', 'Licence number (CNH)', values[4], { error: errors[4], off, numeric: true })}
  ${field('category', 'Licence category', `<select ${attributes('category', { hint: true, error: errors[5], off })}>${values[5] ? '' : '<option>Choose</option>'}${CATEGORIES.map((name) => `<option${name === values[5] ? ' selected' : ''}>${name}</option>`).join('')}</select>`, { hint: 'Only A or AB can rent', error: errors[5] })}
  ${actions(off ? '<button type="button" class="main" disabled>Sign up</button>' : submit('Sign up', 'signup-loading', 'photo-form'))}</form>`;

state('signup-form', 'start', () => signup());
state('signup-form-b', 'start', () => signup({ b: true }));
state('signup-loading', 'loading', () => signup({ off: true, top: busy('Signing you up') }), drawnWithA);
state('signup-fields', 'error', () => signup({
  values: ['', '', '12.345.678/0001-00', '2013-05-15', '123456', ''], top: bad('Correct the 6 fields below. Nothing was stored'),
  errors: ['Identifier is required', 'Name is required', 'CNPJ is not valid', 'Driver must be at least 18 years old', 'CNH must have 11 digits', 'CNH type is required: A, B or AB'],
}), drawnWithA);
state('signup-cnpj-exists', 'error', () => signup({ top: bad('CNPJ already exists') }), drawnWithA);
state('signup-cnh-exists', 'error', () => signup({ top: bad('CNH already exists') }), drawnWithA);
state('signup-identifier-exists', 'error', () => signup({ top: bad('Identifier already exists') }), { decided: [['PA-92, option B', 'This refusal exists only if the driver types the identifier (option A), as the API asks today.']] });
state('signup-already', 'error', () => `${h1('Sign up as a driver')}${bad('You are already registered as a driver')}${actions(button('Open my registration', 'registration-loading', 'registration-view'))}`, { open: [['#29', 'The sentence the API will answer to a second sign-up.']] });
state('signup-no-answer', 'error', () => signup({ top: bad(`No answer arrived. You may be registered already: open My registration before sending again. ${link('My registration', 'registration-loading', 'registration-view')}`) }), drawnWithA);

// ---- photo ----

const photo = (content) => `${h1('Photo of your licence')}${content}`;
const HINT = '<p class="hint">PNG or BMP, up to 5 MB</p>';
const file = (name, size) => `<p class="file"><strong>${name}</strong> <span>${size}</span></p>`;
const choose = (label = 'Choose the photo', look = 'main') => button(label, 'photo-chosen', '', look);
const send = (label = 'Send') => button(label, 'photo-loading', 'photo-done');

state('photo-form', 'empty', () => photo(`${good('You are registered. Send the photo of your licence: without it you cannot rent')}<div class="drop">${choose()}${HINT}</div>`), { say: '"Choose the photo" opens no window: it goes on as if licence.png had been chosen.' });
state('photo-chosen', 'start', () => photo(`${file('licence.png', '1.2 MB')}${HINT}${actions(send(), choose('Choose another', 'second'))}`));
state('photo-loading', 'loading', () => photo(`${busy('Sending the photo')}${file('licence.png', '1.2 MB')}${actions('<button type="button" class="main" disabled>Send</button>')}`));
state('photo-done', 'success', () => photo(`${good('Photo received')}<p>You can rent now.</p>${actions(button('Choose a motorcycle', 'available-loading', 'available-list'), second('See my registration', 'registration-loading', 'registration-view'))}`));
state('photo-replace', 'start', () => photo(`<p>We have a photo. A new one takes its place</p><div class="drop">${choose()}${HINT}</div>`));
state('photo-no-file', 'error', () => photo(`${bad('File is required')}<div class="drop">${choose()}${HINT}</div>`));
state('photo-format', 'error', () => photo(`${bad('Invalid image format. Only PNG and BMP are allowed')}${file('licence.jpg', '2.4 MB')}${HINT}${actions(choose('Choose another'))}`), { planned: [['#24', 'A photo in JPEG is accepted (PA-99). Today it is refused, as drawn here.']] });
state('photo-too-large', 'error', () => photo(`${bad('The photo is larger than 5242880 bytes')}${file('licence.png', '7.8 MB')}${HINT}${actions(choose('Choose another'))}`));
state('photo-error', 'error', () => photo(`${bad('No answer arrived. Send the photo again: it takes the place of the one before')}${file('licence.png', '1.2 MB')}${actions(send('Send again'))}`));

// ---- registration ----

const registration = (content) => `${h1('My registration')}${content}`;
const driverFacts = (received) => facts([['Name', 'Driver One'], ['Identifier', 'DRV-001'], ['Company number (CNPJ)', '12.345.678/0001-95'], ['Birth date', '15 May 1990'], ['Licence number (CNH)', '12345678901'], ['Licence category', 'A']])
  + (received ? good('Licence photo: received') : message('warn', 'note', '!', 'Licence photo: not sent'));
const identifierShown = { decided: [['PA-92, option B', 'The driver does not see an identifier: the real screen does not have that line.']] };

state('registration-loading', 'loading', () => registration(busy('Loading your registration')));
state('registration-view', 'success', () => registration(driverFacts(true) + actions(button('Choose a motorcycle', 'available-loading', 'available-list'), second('Send another photo', 'photo-replace'))), identifierShown);
state('registration-no-photo', 'empty', () => registration(driverFacts(false) + actions(button('Send the photo', 'photo-form'))), identifierShown);
state('registration-none', 'empty', () => registration(nothing('You are not registered as a driver yet', button('Sign up', 'signup-form-b'))));
state('registration-error', 'error', () => registration(bad(FAILED) + actions(button('Try again', 'registration-loading', 'registration-view'))));

// ---- available ----

const plans = () => `<fieldset class="plans"><legend>1. Plan</legend>${PLANS.map(([days, day, total, early], i) => `<label class="plan" data-plan="${days}">
  <input type="radio" name="plan"${i ? '' : ' checked'}><span class="days">${days} days</span><span class="sum" data-field="total">${total}</span>
  <span class="terms"><span><b data-field="day">${day}</b> a day, <b data-field="extra">R$ 50.00</b> each extra day</span><span>Early return: <b data-field="early">${early}</b></span></span></label>`).join('')}</fieldset>`;
const available = (list, top = '') => `${h1('Choose a plan and a motorcycle')}<p>The rental starts tomorrow, 11 June 2030.</p>${top}${plans()}<h2>2. Motorcycle</h2>${list}`;
const cards = (...plates) => `<ul class="cards">${bikes(...plates).map(([name, , year, model]) => `<li>${plate(name)}<p><strong>${model}</strong><br>${year}</p><button type="button" class="second" ${goTo('confirm-form')} aria-label="Choose ${model}, ${name}">Choose</button></li>`).join('')}</ul>`;
const PAGE_1 = ['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19', 'JKL1234'];
const signedIn = { decided: [['#28', 'The plans are public and the motorcycles ask for a sign-in: the driver is signed in here.']] };
const startNotGiven = { ...signedIn, open: [['#36', 'Where the day the rental starts comes from before the rental exists: no answer of the API brings it.']] };
const chooseNote = { ...startNotGiven, say: 'Whatever is chosen, the walk goes on with ABC1D23 for 7 days.' };

state('available-loading', 'loading', () => `${h1('Choose a plan and a motorcycle')}${busy('Loading motorcycles and plans')}`, signedIn);
state('available-list', 'success', () => available(cards(...PAGE_1) + pager(1, 2, 6, null, 'available-page-2')), chooseNote);
state('available-page-2', 'success', () => available(cards('MNO5P67') + pager(2, 2, 6, 'available-list', null)), chooseNote);
state('available-empty', 'empty', () => available(nothing('No motorcycle is free now', second('Look again', 'available-loading', 'available-list'))), startNotGiven);
state('available-changed', 'success', () => available(cards('ABC1D23', 'XYZ9K87', 'BRA2E19', 'JKL1234', 'MNO5P67') + pager(1, 1, 5, null, null), news('DEF4G56 was just rented and left the list')), chooseNote);
state('available-reconnecting', 'error', () => available(cards(...PAGE_1) + pager(1, 2, 6, null, 'available-page-2'), bad('Live updates stopped. Reconnecting')), chooseNote);
state('available-error', 'error', () => `${h1('Choose a plan and a motorcycle')}${bad(FAILED)}${actions(button('Try again', 'available-loading', 'available-list'))}`, signedIn);

// ---- confirm ----

const summary = () => `<div class="bike">${plate('ABC1D23')}<p><strong>Model A</strong><br>2030</p></div>${facts([...R1, ['A day', 'R$ 30.00'], ['Total', 'R$ 210.00', 'final']])}`;
const confirm = (top, ...items) => `${h1('Check and confirm')}${top}${summary()}${actions(...items)}`;
const rent = (label) => button(label, 'confirm-loading', 'confirm-done');
const another = () => button('Choose another motorcycle', 'available-loading', 'available-list');
const myRentals = (label = 'See my rentals') => button(label, 'rentals-loading', 'rentals-list');

state('confirm-form', 'start', () => confirm('', rent('Confirm the rental'), second('Change plan or motorcycle', 'available-list')), { open: [['#36', 'Where the start and the expected end come from before the rental exists: no answer of the API brings them.']] });
state('confirm-loading', 'loading', () => confirm(busy('Renting'), '<button type="button" class="main" disabled>Confirm the rental</button>'));
state('confirm-done', 'success', () => `${h1('Rental confirmed')}${good('Rented. It starts tomorrow, 11 June 2030')}${summary()}${actions(myRentals())}`);
state('confirm-category-b', 'error', () => confirm(`${bad('Driver cannot rent. Only drivers with CNH type A or AB are allowed')}<p>Your licence is of category B.</p>`, button('See my registration', 'registration-loading', 'registration-view')), { say: 'Seen as a driver whose licence is of category B, and not as Driver One.' });
state('confirm-has-rental', 'error', () => confirm(`${bad('Driver already has an active rental')}<p>Return that motorcycle before renting another.</p>`, myRentals()));
state('confirm-motorcycle-gone', 'error', () => confirm(bad('Motorcycle not found'), another()));
state('confirm-motorcycle-taken', 'error', () => confirm(`${bad('Motorcycle is not available')}<p>Someone rented it first. Nothing was charged.</p>`, another()));
state('confirm-busy', 'error', () => confirm(bad('The motorcycle was changed or deleted by another request. Read it again and repeat the operation'), rent('Try again'), second('Choose another motorcycle', 'available-loading', 'available-list')));
state('confirm-no-photo', 'error', () => confirm(bad('Send the photo of your licence before renting'), button('Send the photo', 'photo-form')), { open: [['#57', 'The status and the sentence. That the photo is required is decided.']] });
state('confirm-not-registered', 'error', () => confirm(bad('Register as a driver before renting'), button('Sign up', 'signup-form-b')), { open: [['#29', 'The sentence the API will answer.']] });
state('confirm-no-answer', 'error', () => confirm(bad('No answer arrived. Try again: you will not rent twice'), rent('Try again')));
state('confirm-still-running', 'loading', () => confirm(busy('Your first request is still being processed. Trying again in a moment'), '<button type="button" class="main" disabled>Confirm the rental</button>'));

// ---- rentals and rental ----

const answerHasNoBike = { planned: [['#36', 'The answer of a rental gains the model and the plate (PA-99). Today it has only the id of the motorcycle.']] };
const rentals = (content) => `${h1('My rentals')}${content}`;
const rentalCard = (name, status, rows, action = '') => `<li class="rental"><div class="bike">${plate(name)}<p><strong>Model A</strong><br><span class="status ${status.toLowerCase()}">${status}</span></p></div>${facts(rows)}${action}</li>`;

state('rentals-loading', 'loading', () => rentals(busy('Loading your rentals')));
state('rentals-list', 'success', () => rentals(`<ul class="cards">
  ${rentalCard('ABC1D23', 'Active', R1, second('Open this rental', 'rental-loading', 'rental-active'))}
  ${rentalCard('XYZ9K87', 'Completed', [['Plan', '7 days'], ['Starts', '1 May 2030'], ['Expected end', '8 May 2030'], ['Returned', '8 May 2030'], ['Charged', 'R$ 210.00']])}</ul>`), answerHasNoBike);
state('rentals-empty', 'empty', () => rentals(nothing('You have no rental yet', button('Choose a motorcycle', 'available-loading', 'available-list'))));
state('rentals-error', 'error', () => rentals(bad(FAILED) + actions(myRentals('Try again'))));

const rental = (content) => `${h1('Your rental')}${content}`;
const bike = (status) => `<div class="bike">${plate('ABC1D23')}<p><strong>Model A</strong><br><span class="status ${status.toLowerCase()}">${status}</span></p></div>`;

state('rental-loading', 'loading', () => rental(busy('Loading the rental')));
state('rental-active', 'success', () => rental(bike('Active') + facts([...R1, ['A day', 'R$ 30.00'], ['Total of the plan', 'R$ 210.00', 'final']]) + actions(button('Return this motorcycle', 'return-form'))), { ...answerHasNoBike, say: 'The scene moves to 14 June 2030, three days after the start.' });
state('rental-completed', 'success', () => rental(bike('Completed') + facts([...R1, ['Returned', '14 June 2030'], ['Penalty', 'R$ 24.00'], ['Extra days', 'R$ 0.00'], ['Charged', 'R$ 114.00', 'final']]) + good('Payment confirmed') + actions(second('Back to my rentals', 'rentals-loading', 'rentals-list'))), { ...answerHasNoBike, open: [['#68', 'Where the state of the payment is read.']], say: 'The list of rentals is one fixed picture: it still shows this rental as active.' });
state('rental-not-found', 'error', () => rental(bad('Rental not found') + actions(myRentals())));
state('rental-error', 'error', () => rental(bad(FAILED) + actions(button('Try again', 'rental-loading', 'rental-active'))));

// ---- return ----

const DAYS = [['return-start-day', '11 June 2030'], ['return-early', '14 June 2030'], ['return-on-day', '18 June 2030'], ['return-late', '20 June 2030']];
const RULE = '<p class="hint">You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate.</p>';
const seeAmount = (label = 'See the amount') => button(label, 'return-simulating', 'return-early');
const rentalOf = (plan, dates) => `<p>Your rental of ${plan}, ${dates}.</p>`;
/** `chosen`: the state whose day is marked in "Try another day"; with none, the list is not shown. */
const returning = (date, { chosen, top = '', off, wide = rentalOf('7 days', '11 to 18 June 2030') } = {}, content = '') => `${h1('Return the motorcycle')}${wide}${top}
  <div class="days-row">${text('return-date', 'Return date', date, { fixed: true, off })}
  ${chosen ? field('other-day', 'Try another day', `<select id="other-day" data-choose>${DAYS.map(([name, day]) => `<option value="${name}"${name === chosen ? ' selected' : ''}>${day}</option>`).join('')}</select>`) : ''}</div>${RULE}${content}`;
const amounts = (name) => {
  const [date, days, base, penalty, extra, final, sentence] = RETURNS[name];
  return `<p class="said">${sentence}</p>${facts([['Return date', date, 'date'], ['Days used', days, 'days'], ['Days charged', base, 'base'], ['Penalty', penalty, 'penalty'], ['Extra days', extra, 'extra'], ['Final amount', final, 'final']])}`;
};
const fixedDay = 'The date is fixed by the state: the field is not typed, and the list has the four days that were drawn.';
const elsewhere = { say: `${fixedDay} The walk goes on from 14 June: ${link('go back to that day', 'return-early')}.` };

state('return-form', 'start', () => returning('14 June 2030', { chosen: 'return-early' }, actions(seeAmount())), { say: fixedDay });
state('return-simulating', 'loading', () => returning('14 June 2030', { top: busy('Calculating'), off: true }, actions('<button type="button" class="main" disabled>See the amount</button>')));
state('return-early', 'success', () => returning('14 June 2030', { chosen: 'return-early' }, amounts('return-early') + actions(button('Return this motorcycle', 'return-confirm'))), { say: fixedDay });
state('return-on-day', 'success', () => returning('18 June 2030', { chosen: 'return-on-day' }, amounts('return-on-day')), elsewhere);
state('return-late', 'success', () => returning('20 June 2030', { chosen: 'return-late' }, amounts('return-late')), elsewhere);
state('return-start-day', 'success', () => returning('11 June 2030', { chosen: 'return-start-day' }, amounts('return-start-day')), elsewhere);
state('return-no-penalty', 'success', () => returning('21 June 2030', { wide: rentalOf('30 days', '11 June to 11 July 2030') }, amounts('return-no-penalty')), { day: '21 June 2030', say: 'This is another rental, R2, of 30 days: a plan with no penalty. It is reached only from the lists above and from the page of all screens.' });
state('return-no-date', 'error', () => returning('', { top: bad('Return date is required') }, actions(seeAmount())));
state('return-before-start', 'error', () => returning('10 June 2030', { top: bad('Return date cannot be before the rental start date') }, actions(seeAmount())));
state('return-too-far', 'error', () => returning('31 December 9999', { top: bad('Return date is too far in the future') }, actions(seeAmount())));
state('return-error', 'error', () => returning('14 June 2030', { top: `${bad(FAILED)}<p>Nothing was stored</p>` }, actions(seeAmount('Try again'))));

const RETURNED = 'return-done payment-waiting payment-confirmed';
const confirmReturn = (label) => button(label, 'return-loading', RETURNED);
const daysNotGiven = { open: [['PA-99', 'Days used: the answer of a registered return does not bring them, only the simulation does.']] };
const charge = () => facts([['Return date', '14 June 2030'], ['Days used', '3'], ['Final amount', 'R$ 114.00', 'final']]);
const closing = (top, ...items) => `${h1('Confirm the return')}${top}${charge()}${actions(...items)}`;
const backToDate = () => button('Choose the date again', 'return-form');

state('return-confirm', 'start', () => closing('<p>Return on 14 June 2030 for R$ 114.00? It cannot be undone</p>', confirmReturn('Confirm the return'), second('Go back', 'return-early')));
state('return-loading', 'loading', () => closing(busy('Registering the return'), '<button type="button" class="main" disabled>Confirm the return</button>'));
state('return-done', 'success', () => `${h1('Motorcycle returned')}${good('Returned. R$ 114.00. The charge was asked for')}${charge()}${actions(button('Follow the payment', 'payment-waiting', 'payment-confirmed'))}`, { ...daysNotGiven, say: 'Reached from the confirmation, it goes on to the payment by itself after 3 seconds.' });
state('return-done-b', 'success', () => `${h1('Motorcycle returned')}${good('Returned. R$ 114.00 to pay')}${charge()}${actions(button('Pay now', 'payment-asking-b', 'payment-waiting payment-confirmed'))}`, daysNotGiven);
state('return-not-active', 'error', () => `${h1('Return the motorcycle')}${bad('Rental is not active')}<p>It was already returned.</p>${actions(button('See the rental', 'rental-loading', 'rental-completed'))}`);
state('return-before-today', 'error', () => returning('12 June 2030', { top: bad("Return date cannot be before today. Send today's date") }, actions(backToDate())));
state('return-after-end', 'error', () => returning('20 June 2030', { top: bad("Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed") }, actions(backToDate())));
state('return-no-answer', 'error', () => closing(bad('No answer arrived. Try again: the motorcycle will not be returned twice'), confirmReturn('Try again')));
state('return-still-running', 'loading', () => closing(busy('Your first request is still being processed. Trying again in a moment'), '<button type="button" class="main" disabled>Confirm the return</button>'));

// ---- payment ----

const payment = (top, ...items) => `${h1('Payment of the rental')}${top}<p class="amount">R$ 114.00</p><p class="simulated">Simulated payment: no real money moves</p>${items.length ? actions(...items) : ''}`;
const onlyB = { decided: [['PA-93, option A', 'This state exists only if the screen asks for the charge (option B), which was not chosen.']] };

state('payment-waiting', 'loading', () => payment(busy('Waiting for payment')), { live: true, say: 'Reached from a return, the confirmation arrives by itself after 3 seconds.' });
state('payment-confirmed', 'success', () => payment(good('Payment confirmed'), second('See the rental', 'rental-loading', 'rental-completed')));
state('payment-reconnecting', 'error', () => payment(bad('Live updates stopped. Reconnecting; the state will be read again')));
state('payment-late', 'error', () => payment(bad('The confirmation has not arrived. The rental stays waiting for payment')), { decided: [['#66', 'The rental stays waiting, and the charge is asked for again each hour.']] });
state('payment-asking-b', 'loading', () => payment(busy('Asking for the charge')), onlyB);
state('payment-not-asked-b', 'error', () => payment(bad('We do not know if the charge was asked for'), button('Try again', 'payment-asking-b', 'payment-waiting payment-confirmed')), onlyB);

// ---- Around the screen: menu, notes, index ----

const MENUS = {
  admin: ['Admin One', [['Motorcycles', ['fleet', 'new'], 'fleet-loading', 'fleet-list'], ['Notifications', ['notifications'], 'notifications-loading', 'notifications-list']]],
  driver: ['Driver One', [['Rent', ['available', 'confirm'], 'available-loading', 'available-list'], ['My rentals', ['rentals', 'rental', 'return', 'payment'], 'rentals-loading', 'rentals-list'], ['My registration', ['registration', 'signup', 'photo'], 'registration-loading', 'registration-view']]],
};
const menuOf = ({ role, screen }) => {
  if (!MENUS[role]) return '';
  const [person, items] = MENUS[role];
  return `<p class="who">${person}</p>${link('Sign out', 'signin-signed-out')}
  <nav aria-label="Main">${items.map(([label, screens, go, then]) => link(label, go, then).replace('<a ', screens.includes(screen) ? '<a aria-current="page" ' : '<a ')).join('')}</nav>`;
};

const SWITCHES = [
  {
    point: 'PA-92', chosen: 'B', question: 'Does the driver type an identifier?',
    options: [
      ['signup-form', 'A. The driver types it', 'As the API asks today. One more field, and one more refusal: an identifier that exists already.'],
      ['signup-form-b', 'B. The driver does not see it', 'The platform makes the code itself (planned, #29). Today the API asks for it.'],
    ],
  },
  {
    point: 'PA-93', chosen: 'A', question: 'Who asks for the charge?',
    options: [
      ['return-done', 'A. The platform', 'It asks when it registers the return (planned, #320). The amount never comes from the browser.'],
      ['return-done-b', 'B. The screen', 'If the driver closes the page first, the rental is returned and no charge exists. And the request can fail.'],
    ],
  },
];
const switchOf = (name) => SWITCHES.filter(({ options }) => options.some(([at]) => at === name)).map(({ point, chosen, question, options }) => `<section class="switch"><h2>Decided: ${point}, option ${chosen}</h2><p>${question}</p>
  ${options.map(([at, label, brings]) => `<div><button type="button" class="second" ${goTo(at)} aria-pressed="${at === name}">${label}</button><p>${brings}</p></div>`).join('')}</section>`).join('');
const listOf = (title, points = []) => (points.length ? `<h2>${title}</h2><ul>${points.map(([where, what]) => `<li><strong>${where}</strong> ${what}</li>`).join('')}</ul>` : '');
const notesOf = (name, { open, decided, planned, say }) => switchOf(name)
  + listOf('Decided', decided) + listOf('Planned', planned) + listOf('Not decided', open)
  + (say ? `<h2>About the prototype</h2><p>${say}</p>` : '');

const WHO = { both: 'Administrator and driver', admin: 'Administrator', driver: 'Driver' };
const indexPage = () => `${h1('Screens of the motorcycle rental')}
  <p>A prototype to look at and approve. The data is fake, nothing is calculated and nothing is sent.</p>
  ${actions(button('Walk as administrator', 'signin-start'), button('Walk as driver', 'signin-start'))}
  <p class="hint">In a walk, press the main button of each screen. The lists at the top open any other state.</p>
  <div class="index">${Object.entries(SCREENS).map(([screen, { title, role }]) => `<section><h2>${title}</h2><p>${WHO[role]}</p><ul>${Object.entries(STATES).filter(([, one]) => one.screen === screen).map(([name, one]) => `<li><a href="#${name}">${name}</a> <span>${one.kind}</span></li>`).join('')}</ul></section>`).join('')}</div>`;
const UNKNOWN = `${h1('This state does not exist')}<p><a href="#">See all the screens</a></p>`;

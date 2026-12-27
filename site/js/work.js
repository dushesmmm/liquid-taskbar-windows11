// Кнопка «Работа»: свой набор окон и вкладок. Плюс открывает поиск, который на ходу предлагает, что добавить (WorkPanel.cs).
import { apps, icons } from './icons.js';
import { t } from './words.js';
import { state, set, el, button } from './state.js';
import { closePanel, openChild } from './panels.js';
import { launch } from './bar.js';
import { menuPanel } from './popups.js';
import { frame, line } from './lists.js';
import { search } from './start.js';

/** Вкладки на сайте открываем в нарисованном браузере: настоящих окон не плодим. */
export function startWork() { closePanel(); state.work.filter(w => w.on).forEach((w, i) => setTimeout(() => launch(w.app ?? 'web'), i * 180)); }
const address = s => /^(https?:\/\/)?(localhost|[\w-]+(\.[\w-]+)*\.[a-zа-я]{2,})(:\d+)?(\/\S*)?$/i.test(s) ? s.replace(/^https?:\/\/(www\.)?/i, '').replace(/\/$/, '') : null;

export function workPanel(p, back) {
  let adding = !state.work.length;
  const plus = button('ico', icons.plus, () => { adding = true; show(); }, t('addRow'));
  const body = frame(p, () => adding && state.work.length ? (adding = false, show()) : back(), t('work'), plus, t('openAll'), startWork);
  const save = work => { set({ work }); adding = false; show(); }, put = item => save([...state.work, { ...item, on: true }]);
  function show() {
    body.replaceChildren(); if (adding) return find();
    state.work.forEach((w, i) => body.append(line({
      icon: w.app ? apps[w.app] : icons.globe, title: w.app ? t(w.app) : w.site, note: t(w.app ? 'appRow' : 'tabRow'), on: w.on,
      run: () => save(state.work.map((x, k) => k === i ? { ...x, on: !x.on } : x)),
      menu: at => openChild(at, 'menu', (q, close) => menuPanel(q, close, [...(i ? [[t('moveUp'), () => move(i, i - 1)]] : []), ...(i < state.work.length - 1 ? [[t('moveDown'), () => move(i, i + 1)]] : []), [t('remove'), () => save(state.work.filter((_, k) => k !== i))]])),
    })));
    body.append(line({ icon: icons.plus, title: t('addRow'), note: t('addNote'), run: () => { adding = true; show(); } }));
  }
  const move = (a, b) => { const w = [...state.work]; [w[a], w[b]] = [w[b], w[a]]; save(w); };
  function find() {
    const input = Object.assign(el('input'), { type: 'text', placeholder: t('what'), ariaLabel: t('what'), autocomplete: 'off', spellcheck: false }), box = el('label', 'typing'), found = el('div'); let first;
    box.append(input); box.insertAdjacentHTML('beforeend', icons.search); body.append(box, found);
    const offer = () => {
      const q = input.value.trim(), site = address(q), rows = !q ? [{ icon: icons.globe, title: t('tabRow'), note: t('hintTab') }, { icon: icons.appIcon, title: t('appRow'), note: t('hintApp') }]
        : [...(site ? [{ icon: icons.globe, title: site, note: t('newTab'), run: () => put({ site }) }] : []), ...search(q).filter(r => apps[r.key]).map(r => ({ icon: r.icon, title: t(r.key), note: t('appRow'), run: () => put({ app: r.key }) }))];
      if (!rows.length) rows.push({ icon: icons.search, title: t('nothingFound'), note: t('wholeLink') });
      first = rows[0].run; found.replaceChildren(...rows.map(line)); if (first) found.firstChild.classList.add('sel');
    };
    input.addEventListener('input', offer); input.addEventListener('keydown', e => { if (e.key === 'Enter') first?.(); }); offer(); requestAnimationFrame(() => input.focus({ preventScroll: true }));
  }
  show();
}

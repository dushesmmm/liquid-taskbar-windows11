// Один набор: сетка 24, линия 1.6. Значки программ двух видов: прозрачные и цветные.
const line = s => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${s}</svg>`;
const solid = s => `<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">${s}</svg>`;

export const icons = {
  start: solid('<rect x="3" y="3" width="8" height="8" rx="2.4"/><rect x="13" y="3" width="8" height="8" rx="2.4"/><rect x="3" y="13" width="8" height="8" rx="2.4"/><rect x="13" y="13" width="8" height="8" rx="2.4"/>'),
  wifi: line('<path d="M2.5 9.5a14 14 0 0 1 19 0M5.7 13a9.2 9.2 0 0 1 12.6 0M8.9 16.4a4.6 4.6 0 0 1 6.2 0"/><circle cx="12" cy="19.2" r=".9" fill="currentColor"/>'),
  volume: line('<path d="M3 9.5v5h3.5L11 18.5v-13L6.5 9.5z"/><path d="M14.5 9.2a4 4 0 0 1 0 5.6M17 6.7a7.5 7.5 0 0 1 0 10.6"/>'),
  mute: line('<path d="M3 9.5v5h3.5L11 18.5v-13L6.5 9.5zM15 9.5l5 5M20 9.5l-5 5"/>'),
  sun: line('<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/>'),
  cloud: solid('<path d="M7 19a4.5 4.5 0 0 1-.6-8.96 6 6 0 0 1 11.5 1.5A3.8 3.8 0 0 1 17.5 19z"/>'),
  partly: solid('<circle cx="16" cy="8" r="3.6"/><path d="M16 1.5v1.6M21.9 8h-1.3M20.3 3.7l-1 1M11.7 3.7l1 1" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/><path d="M6.3 20.5a4 4 0 0 1-.5-7.97 5.3 5.3 0 0 1 10.2 1.4 3.4 3.4 0 0 1-.4 6.57z"/>'),
  rain: line('<path d="M7 15a4 4 0 0 1-.5-7.97 5.6 5.6 0 0 1 10.7 1.4A3.3 3.3 0 0 1 17 15M8 18.5l-.8 2M12.4 18.5l-.8 2M16.8 18.5l-.8 2"/>'),
  bluetooth: line('<path d="M7 7.5l10 9-5 4.5V3l5 4.5-10 9"/>'),
  moon: line('<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4a8.5 8.5 0 1 0 10.5 10.5z"/>'),
  gear: line('<path d="M4 7h9M17 7h3M4 17h3M11 17h9"/><circle cx="15" cy="7" r="2.2"/><circle cx="9" cy="17" r="2.2"/>'),
  search: line('<circle cx="10.5" cy="10.5" r="6"/><path d="M15 15l5.5 5.5"/>'),
  globe: line('<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c5 5.5 5 12.5 0 18M12 3c-5 5.5-5 12.5 0 18"/>'),
  picture: line('<rect x="3" y="4.5" width="18" height="15" rx="3"/><path d="M3.5 17l5-5 4 4 2.5-2.5 5.5 5"/><circle cx="15.5" cy="9" r="1.4"/>'),
  next: solid('<path d="M5 5.6v12.8a1 1 0 0 0 1.56.83l9.3-6.4a1 1 0 0 0 0-1.66l-9.3-6.4A1 1 0 0 0 5 5.6z"/><rect x="17.5" y="4.8" width="2.2" height="14.4" rx="1.1"/>'),
  play: solid('<path d="M7 4.9v14.2a1 1 0 0 0 1.54.84l11-7.1a1 1 0 0 0 0-1.68l-11-7.1A1 1 0 0 0 7 4.9z"/>'),
  pause: solid('<rect x="6" y="4.5" width="4" height="15" rx="1.4"/><rect x="14" y="4.5" width="4" height="15" rx="1.4"/>'),
  back: line('<path d="M9 5.5h10a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H9L3 12zM12 9.5l5 5M17 9.5l-5 5"/>'),
  bell: line('<path d="M6 16.5V11a6 6 0 0 1 12 0v5.5l1.5 1.8h-15zM10 20.6a2.2 2.2 0 0 0 4 0"/>'),
  trash: line('<path d="M4.5 6.5h15M9.5 6V4h5v2M6.5 6.5l1 13.5h9l1-13.5M10.2 10.5v5.5M13.8 10.5v5.5"/>'),
  left: line('<path d="M19.5 12h-15M11 5.5L4.5 12l6.5 6.5"/>'),
  cross: line('<path d="M7 7l10 10M17 7L7 17"/>'),
  claude: line('<path d="M12 4v16M4 12h16M6.3 6.3l11.4 11.4M17.7 6.3L6.3 17.7" stroke-width="2.2"/>'),
  memory: line('<rect x="2.8" y="7" width="18.4" height="9.5" rx="1.8"/><path d="M7 10v3.4M12 10v3.4M17 10v3.4M6 16.5v2.3M10 16.5v2.3M14 16.5v2.3M18 16.5v2.3"/>'),
  gpu: line('<rect x="2.8" y="5.5" width="18.4" height="12" rx="2.2"/><circle cx="14.5" cy="11.5" r="3.2"/><path d="M6.3 9v5M5.5 17.5v2.3M9.5 17.5v2.3"/>'),
  cpu: line('<rect x="6" y="6" width="12" height="12" rx="2"/><path d="M9 2.8v3M15 2.8v3M9 18.2v3M15 18.2v3M2.8 9h3M2.8 15h3M18.2 9h3M18.2 15h3"/>'),
};

const app = s => `<svg class="app" viewBox="0 0 24 24" aria-hidden="true">${s}</svg>`;
// Прозрачность слоёв вместо цветов: --a и --b заданы в bar.css, у цветных значков там краски.
export const apps = {
  tasks: app('<rect class="b" x="2.5" y="3.5" width="19" height="17" rx="3.5"/><path class="line" d="M5.5 13h3l2-5.5 3 9 2-3.5h3"/>'),
  folder: app('<path class="b" d="M2.5 5.5A1.5 1.5 0 0 1 4 4h5l2 2.5h9A1.5 1.5 0 0 1 21.5 8v10a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z"/><path class="a" d="M2.5 10h19v8.2a1.8 1.8 0 0 1-1.8 1.8H4.3a1.8 1.8 0 0 1-1.8-1.8z"/>'),
  web: app('<circle class="b" cx="12" cy="12" r="9.5"/><path class="a" d="M12 2.5c3.6 2.6 5.2 5.7 5.2 9.5s-1.6 6.9-5.2 9.5c-3.6-2.6-5.2-5.7-5.2-9.5S8.4 5.1 12 2.5z"/><path class="c" d="M2.5 10.8h19v2.4h-19z"/>'),
  code: app('<rect class="b" x="2.5" y="3.5" width="19" height="17" rx="3.5"/><path class="line" d="M9.5 8.5L6 12l3.5 3.5M14.5 8.5L18 12l-3.5 3.5"/>'),
  photo: app('<rect class="b" x="2.5" y="3.5" width="19" height="17" rx="3.5"/><circle class="a" cx="16" cy="8.5" r="2"/><path class="a" d="M2.5 17.5l6-6.5 4.5 5 2.5-2.5 6 5a3 3 0 0 1-3 2h-13a3 3 0 0 1-3-3z"/>'),
  calc: app('<rect class="b" x="4" y="2.5" width="16" height="19" rx="3"/><rect class="a" x="6.5" y="5" width="11" height="4" rx="1.2"/><path class="a" d="M6.5 11.5h2.7v2.7H6.5zM10.65 11.5h2.7v2.7h-2.7zM14.8 11.5h2.7v7h-2.7zM6.5 15.8h2.7v2.7H6.5zM10.65 15.8h2.7v2.7h-2.7z"/>'),
};

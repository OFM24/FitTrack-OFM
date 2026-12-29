// Cuenta atrás entre series. Usa la hora de fin, no los tics: sigue bien aunque el móvil duerma la página.
import { h, tiempo } from './base.js';

const barra = document.getElementById('descanso');
let fin = 0, reloj = null;

export function empezarDescanso(segundos) {
  if (segundos <= 0) return pararDescanso();
  fin = Date.now() + segundos * 1000;
  const cuenta = h('span', { class: 'crono', role: 'timer' });
  const mostrar = () => {
    const quedan = Math.ceil((fin - Date.now()) / 1000);
    cuenta.textContent = quedan > 0 ? tiempo(quedan) : 'A por la siguiente';
    if (quedan <= 0) { clearInterval(reloj); reloj = null; navigator.vibrate?.(300); }
  };
  barra.replaceChildren(h('div', { class: 'fila' }, h('span', { class: 'crece' }, 'Descanso'), cuenta,
    h('button', { onclick: () => { empezarDescanso(Math.max(0, Math.ceil((fin - Date.now()) / 1000)) + 30); } }, '+30 s'), h('button', { class: 'principal', onclick: pararDescanso }, 'Quitar')));
  clearInterval(reloj);
  reloj = setInterval(mostrar, 250);
  mostrar();
  barra.hidden = false;
}

export function pararDescanso() {
  clearInterval(reloj);
  reloj = null;
  barra.hidden = true;
}

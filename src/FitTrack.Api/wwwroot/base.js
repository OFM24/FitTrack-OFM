// Piezas comunes. Sin dependencias: el texto se inserta siempre como nodos, nunca como HTML.

export function h(etiqueta, atributos = {}, ...hijos) {
  const nodo = document.createElement(etiqueta);
  for (const [nombre, valor] of Object.entries(atributos ?? {})) {
    if (valor === null || valor === undefined || valor === false) continue;
    if (nombre.startsWith('on')) nodo.addEventListener(nombre.slice(2), valor);
    else if (nombre === 'value' || nombre === 'checked') nodo[nombre] = valor;
    else nodo.setAttribute(nombre, valor === true ? '' : valor);
  }
  nodo.append(...hijos.flat(Infinity).filter(x => x !== null && x !== undefined && x !== false));
  return nodo;
}

export function svg(etiqueta, atributos = {}, ...hijos) {
  const nodo = document.createElementNS('http://www.w3.org/2000/svg', etiqueta);
  for (const [nombre, valor] of Object.entries(atributos)) nodo.setAttribute(nombre, valor);
  nodo.append(...hijos.flat());
  return nodo;
}

export const icono = nombre => svg('svg', { class: 'icono', 'aria-hidden': 'true' }, svg('use', { href: 'iconos.svg#' + nombre }));
export const vacio = (dibujo, ...contenido) => h('div', { class: 'panel vacio' }, icono(dibujo), contenido);

// ---------- Servidor ----------

export class ErrorApi extends Error {
  constructor(estado, mensaje) { super(mensaje); this.estado = estado; }
}

let alCaducar = () => {};
export const siCaduca = hacer => { alCaducar = hacer; };

export async function api(metodo, ruta, cuerpo) {
  let respuesta;
  try {
    respuesta = await fetch('/api' + ruta, {
      method: metodo,
      headers: { 'X-Requested-With': 'panel', ...(cuerpo ? { 'Content-Type': 'application/json' } : {}) },
      body: cuerpo ? JSON.stringify(cuerpo) : undefined
    });
  } catch { throw new ErrorApi(0, 'No hay conexión con el servidor. No se ha guardado.'); }
  if (respuesta.ok) return respuesta.status === 204 ? null : respuesta.json();
  if (respuesta.status === 401) alCaducar();
  const problema = await respuesta.json().catch(() => null);
  throw new ErrorApi(respuesta.status, problema?.detail ?? (respuesta.status === 400 ? 'Revisa los datos: falta alguno o no es válido.' : `Error ${respuesta.status}.`));
}

// ---------- Mensajes y diálogos ----------

export function avisar(texto, error = false) {
  const nodo = h('div', { class: error ? 'error' : '' }, texto);
  document.getElementById('avisos').append(nodo);
  setTimeout(() => nodo.remove(), error ? 8000 : 4000);
}

/** Acción de un botón: lo desactiva mientras dura y muestra el error si falla. */
export const accion = hacer => async evento => {
  const boton = evento.currentTarget;
  boton.disabled = true;
  try { await hacer(evento); } catch (error) { avisar(error.message, true); } finally { boton.disabled = false; }
};

/** Diálogo con formulario. `enviar` recibe los datos; si falla, sigue abierto con el error. */
export function dialogo({ titulo, cuerpo, boton, peligro, enviar }) {
  const error = h('p', { class: 'error', role: 'alert' });
  const formulario = h('form', {
    onsubmit: async evento => {
      evento.preventDefault();
      const principal = formulario.querySelector('[type=submit]');
      principal.disabled = true;
      error.textContent = '';
      try { await enviar(new FormData(formulario)); caja.close(); }
      catch (e) { error.textContent = e.message; }
      finally { principal.disabled = false; }
    }
  }, h('h2', { id: 'titulo-dialogo' }, titulo), cuerpo, error, h('div', { class: 'fin' },
    h('button', { type: 'button', onclick: () => caja.close() }, 'Volver'),
    h('button', { type: 'submit', class: peligro ? 'peligro' : 'principal' }, boton)));
  const caja = h('dialog', { 'aria-labelledby': 'titulo-dialogo', onclose: () => caja.remove() }, formulario);
  document.body.append(caja);
  caja.showModal();
  return caja;
}

export const confirmar = (titulo, texto, boton, enviar) => dialogo({ titulo, boton, peligro: true, enviar, cuerpo: h('p', {}, texto) });

export const campo = (texto, control) => h('label', {}, texto, control);
export const lista = (atributos, opciones, elegida) => {
  const nodo = h('select', atributos, Object.entries(opciones).map(([valor, texto]) => h('option', { value: valor }, texto)));
  if (elegida !== undefined && elegida !== null) nodo.value = elegida;
  return nodo;
};
export const tabla = (columnas, filas) => h('div', { class: 'panel tabla' }, h('table', {}, h('thead', {}, h('tr', {}, columnas.map(c => h('th', { scope: 'col' }, c)))), h('tbody', {}, filas)));
export const cifras = (...pares) => h('dl', { class: 'cifras' }, pares.filter(Boolean).map(([nombre, valor, unidad]) => h('div', {}, h('dt', {}, nombre), h('dd', {}, valor, unidad && h('small', {}, ' ' + unidad)))));

// ---------- Textos y números ----------

export const UNIDADES = { Kg: 'kg', Lb: 'lb' };
export const MUSCULOS = { Chest: 'Pecho', Back: 'Espalda', Shoulders: 'Hombros', Biceps: 'Bíceps', Triceps: 'Tríceps', Forearms: 'Antebrazos', Quadriceps: 'Cuádriceps', Hamstrings: 'Isquiotibiales', Glutes: 'Glúteos', Calves: 'Gemelos', Adductors: 'Aductores', Core: 'Core', Traps: 'Trapecio', LowerBack: 'Lumbares' };
export const EQUIPOS = { Barbell: 'Barra', EzBar: 'Barra Z', TrapBar: 'Barra hexagonal', Dumbbell: 'Mancuernas', Kettlebell: 'Kettlebell', Machine: 'Máquina', Cable: 'Polea', Bodyweight: 'Peso corporal', Other: 'Otro' };
export const PATRONES = { HorizontalPush: 'Empuje horizontal', VerticalPush: 'Empuje vertical', HorizontalPull: 'Tirón horizontal', VerticalPull: 'Tirón vertical', Squat: 'Sentadilla', Hinge: 'Bisagra de cadera', Lunge: 'Zancada', Core: 'Core', Isolation: 'Aislamiento', Carry: 'Transporte' };
export const CARGAS = { Barbell: 'Barra', Dumbbell: 'Mancuerna', Machine: 'Máquina o polea', Bodyweight: 'Peso corporal, con o sin lastre', Time: 'Tiempo' };
export const SERIES = { Working: 'Efectiva', Warmup: 'Calentamiento', Approach: 'Aproximación', DropSet: 'Drop set', Failure: 'Al fallo' };
export const CARRERAS = { Easy: 'Rodaje', Intervals: 'Series', LongRun: 'Tirada larga', Race: 'Carrera' };
export const RECORDS = { MaxWeight: 'Peso máximo', EstimatedOneRepMax: '1RM estimado', BestSetVolume: 'Volumen en una serie', MostReps: 'Más repeticiones', LongestHold: 'Más tiempo', Fastest1K: '1 km', Fastest5K: '5 km', Fastest10K: '10 km', FastestHalfMarathon: 'Media maratón' };

export const numero = (valor, decimales = 1) => valor.toLocaleString('es', { maximumFractionDigits: decimales });
export const fecha = texto => new Date(texto).toLocaleDateString('es', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' });
export const fechaCorta = texto => new Date(texto).toLocaleDateString('es', { day: 'numeric', month: 'short' });
export const hora = texto => new Date(texto).toLocaleTimeString('es', { timeStyle: 'short' });

/** 3725 → 1:02:05 */
export function tiempo(segundos) {
  const s = Math.round(segundos), dos = n => String(n).padStart(2, '0');
  return s >= 3600 ? `${Math.floor(s / 3600)}:${dos(Math.floor(s / 60) % 60)}:${dos(s % 60)}` : `${Math.floor(s / 60)}:${dos(s % 60)}`;
}

/** 45:30, 1:02:05 o, si no lleva dos puntos, segundos. Vacío: null. */
export function leerTiempo(texto, nombre = 'El tiempo') {
  texto = (texto ?? '').trim();
  if (!texto) return null;
  if (!/^\d+(:[0-5]?\d){0,2}$/.test(texto)) throw new Error(`${nombre} se escribe como 45:30 o 1:02:05.`);
  return texto.split(':').reduce((total, parte) => total * 60 + Number(parte), 0);
}

/** Admite coma o punto decimal. Vacío: null. */
export function leerNumero(texto, nombre = 'El valor') {
  texto = (texto ?? '').trim().replace(',', '.');
  if (!texto) return null;
  if (!/^\d+(\.\d+)?$/.test(texto)) throw new Error(`${nombre} debe ser un número.`);
  return Number(texto);
}

/** Fecha en hora local, como la pide un campo datetime-local. */
export const paraCampo = f => new Date(f.getTime() - f.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
export const deCampo = texto => texto ? new Date(texto).toISOString() : null;

export const peso = p => p ? `${numero(p.value, 2)} ${UNIDADES[p.unit]}` : null;
export const esfuerzo = e => e ? `${e.scale === 'Rir' ? 'RIR' : 'RPE'} ${numero(e.value)}` : null;
export const medida = s => s.seconds ? [tiempo(s.seconds), s.weight?.value > 0 && ` con ${peso(s.weight)}`].filter(Boolean).join('') : s.weight?.value > 0 ? `${peso(s.weight)} × ${s.reps}` : `${s.reps} rep.`;
export const valorRecord = (r, valor = r.value) => ['LongestHold', 'Fastest1K', 'Fastest5K', 'Fastest10K', 'FastestHalfMarathon'].includes(r.kind) ? tiempo(valor)
  : r.kind === 'MostReps' ? `${valor} rep.` : `${numero(valor)} ${UNIDADES[r.unit]}`;
export const nombreRecord = r => r.exerciseName ? `${r.exerciseName}: ${RECORDS[r.kind].toLowerCase().replace('1rm', '1RM')}` : RECORDS[r.kind];

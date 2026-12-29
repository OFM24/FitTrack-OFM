// Entrenar, historial, rutinas, ejercicios y récords.
import { h, icono, vacio, api, avisar, accion, dialogo, confirmar, campo, lista, tabla, cifras, numero, fecha, fechaCorta, hora, tiempo, leerTiempo, leerNumero, paraCampo, deCampo, peso, esfuerzo, medida, valorRecord, nombreRecord,
  UNIDADES, MUSCULOS, EQUIPOS, PATRONES, CARGAS, SERIES, RECORDS } from './base.js';
import { linea } from './graficos.js';
import { empezarDescanso, pararDescanso } from './descanso.js';

const objetivo = o => o && `${o.sets} × ${o.holdSeconds ? tiempo(o.holdSeconds) : o.repMin === o.repMax ? o.repMin : `${o.repMin}–${o.repMax}`}${o.restSeconds ? ` · descanso ${tiempo(o.restSeconds)}` : ''}`;
const minutos = s => { const m = Math.round((new Date(s.finishedAt) - new Date(s.startedAt)) / 60000); return m < 1 ? 'menos de 1 min' : m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${m % 60} min`; };

// ---------- Entrenar ----------

/** Lo escrito en cada ejercicio y aún sin anotar: sobrevive a que se vuelva a dibujar la página. */
const borradores = new Map();

export async function paginaEntrenar(pintar, yo) {
  const activa = await api('GET', '/sesiones/activa');
  if (activa) return pintarActiva(pintar, activa, yo);
  pararDescanso();
  const rutinas = await api('GET', '/rutinas');
  const empezar = datos => accion(async () => { borradores.clear(); pintarActiva(pintar, await api('POST', '/sesiones', datos), yo); });
  pintar(h('div', { class: 'fila' }, h('h1', { class: 'crece titular' }, 'Entrenar'), h('button', { onclick: () => atrasado(rutinas) }, 'Apuntar uno pasado'), h('button', { class: 'principal', onclick: empezar({}) }, 'Entrenamiento libre')),
    rutinas.length === 0 ? vacio('pesa', h('p', {}, 'Aún no tienes rutinas. Empieza libre y añade ejercicios sobre la marcha, o prepara una.'), h('a', { class: 'boton', href: '#/rutinas/nueva' }, 'Crear una rutina'))
      : h('div', { class: 'fichas' }, rutinas.map(r => h('div', { class: 'panel' }, h('div', {}, h('h2', {}, r.name), h('p', { class: 'suave' }, r.exercises.map(e => e.name).join(', '))),
        h('div', {}, h('button', { class: 'principal', onclick: empezar({ templateId: r.id }) }, 'Empezar'))))));
}

function atrasado(rutinas) {
  const ayer = new Date(Date.now() - 864e5);
  dialogo({
    titulo: 'Apuntar un entrenamiento pasado', boton: 'Continuar',
    cuerpo: [campo('Cuándo empezó', h('input', { type: 'datetime-local', name: 'inicio', required: true, max: paraCampo(new Date()), value: paraCampo(ayer) })),
      campo('Rutina', lista({ name: 'rutina' }, { '': 'Ninguna, entrenamiento libre', ...Object.fromEntries(rutinas.map(r => [r.id, r.name])) })),
      h('p', { class: 'suave pequeno' }, 'Después anotas las series como siempre, y al terminar indicas la hora de fin.')],
    enviar: async datos => {
      borradores.clear();
      await api('POST', '/sesiones', { startedAt: deCampo(datos.get('inicio')), templateId: datos.get('rutina') || null });
      window.dispatchEvent(new Event('recargar'));
    }
  });
}

async function elegirEjercicio(alElegir) {
  const ejercicios = await api('GET', '/ejercicios');
  const buscador = h('input', { type: 'search', placeholder: 'Buscar por nombre o músculo', 'aria-label': 'Buscar ejercicio', oninput: () => filtrar() });
  const selector = h('select', { name: 'ejercicio', size: 8, required: true, 'aria-label': 'Ejercicio' });
  const sinTildes = t => t.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
  const filtrar = () => selector.replaceChildren(...ejercicios.filter(e => sinTildes(`${e.name} ${MUSCULOS[e.primaryMuscle]}`).includes(sinTildes(buscador.value.trim()))).map(e => h('option', { value: e.id }, `${e.name} (${MUSCULOS[e.primaryMuscle].toLowerCase()})`)));
  filtrar();
  dialogo({ titulo: 'Añadir ejercicio', boton: 'Añadir', cuerpo: [buscador, h('div', { class: 'selector' }, selector)], enviar: async datos => alElegir(ejercicios.find(e => e.id === datos.get('ejercicio'))) });
}

function pintarActiva(pintar, sesion, yo) {
  const ruta = `/sesiones/${sesion.id}`;
  const refrescar = nueva => { pintarActiva(pintar, nueva, yo); };
  const hacer = (metodo, resto, cuerpo) => accion(async () => refrescar(await api(metodo, ruta + resto, cuerpo)));
  const series = sesion.entries.reduce((n, e) => n + e.sets.length, 0);
  pintar(
    h('div', { class: 'fila' }, h('div', { class: 'crece' }, h('h1', {}, sesion.name), h('p', { class: 'suave' }, `Empezó ${fechaCorta(sesion.startedAt)} a las ${hora(sesion.startedAt)}`)),
      h('button', { onclick: () => describir(sesion, refrescar) }, 'Nombre y notas'), h('button', { class: 'principal', onclick: () => terminar(sesion) }, icono('hecho'), 'Terminar')),
    sesion.reopenReason && h('div', { class: 'panel aviso' }, `Sesión reabierta: ${sesion.reopenReason}`),
    cifras(['Series', String(series)], ['Volumen', numero(sesion.volume, 0), UNIDADES[sesion.unit]]),
    sesion.notes && h('p', {}, sesion.notes),
    sesion.entries.map((e, i) => pintarEjercicio(sesion, e, i, { hacer, refrescar, ruta, yo })),
    sesion.entries.length === 0 && vacio('pesa', h('p', {}, 'Añade el primer ejercicio para empezar a anotar series.')),
    h('div', { class: 'fila' }, h('button', { onclick: accion(() => elegirEjercicio(async e => refrescar(await api('POST', ruta + '/ejercicios', { exerciseId: e.id })))) }, icono('mas'), 'Añadir ejercicio'),
      sesion.entries.length > 1 && h('button', { onclick: () => agrupar(sesion, refrescar) }, icono('unir'), 'Hacer superserie'),
      h('button', { class: 'peligro', onclick: () => confirmar('Cancelar el entrenamiento', 'No contará para tu volumen ni tus récords, y no se podrá recuperar.', 'Cancelar el entrenamiento', async () => {
        await api('POST', ruta + '/cancelar', {});
        pararDescanso();
        location.hash = '#/historial';
      }) }, 'Cancelar entrenamiento')));
}

function pintarEjercicio(sesion, e, i, { hacer, refrescar, ruta, yo }) {
  const base = `/ejercicios/${e.id}`, nombre = `«${e.name}»`;
  const boton = (dibujo, texto, alPulsar, extra) => h('button', { class: 'solo', 'aria-label': `${texto} ${nombre}`, title: texto, onclick: alPulsar, ...extra }, icono(dibujo));
  return h('section', { class: `panel ejercicio ${e.superset ? 'unido' : ''}` },
    h('div', { class: 'relleno bloque' },
      h('div', { class: 'fila' }, h('h2', { class: 'crece' }, h('a', { href: `#/ejercicios/${e.exerciseId}` }, e.name)), e.superset && h('span', { class: 'etiqueta fuerte' }, `Superserie ${e.superset}`),
        h('div', {}, boton('subir', 'Subir', hacer('PUT', base + '/posicion', { position: i }), { disabled: i === 0 }), boton('bajar', 'Bajar', hacer('PUT', base + '/posicion', { position: i + 2 }), { disabled: i === sesion.entries.length - 1 }),
          e.superset && boton('separar', 'Sacar de la superserie', hacer('DELETE', base + '/superserie')), boton('editar', 'Notas de', () => anotar(e, base, ruta, refrescar)),
          boton('borrar', 'Quitar', e.sets.length === 0 ? hacer('DELETE', base) : () => confirmar('Quitar ejercicio', `Se borrarán las ${e.sets.length} series anotadas de ${nombre}.`, 'Quitar', async () => refrescar(await api('DELETE', ruta + base)))))),
      e.target && h('p', { class: 'suave' }, 'Objetivo: ', objetivo(e.target)),
      e.notes && h('p', {}, e.notes),
      e.suggestion && h('p', { class: 'consejo' }, h('strong', {}, 'Hoy: ', e.suggestion.holdSeconds ? tiempo(e.suggestion.holdSeconds) : `${e.suggestion.weight?.value > 0 ? peso(e.suggestion.weight) + ' × ' : ''}${e.suggestion.reps}`), '. ', e.suggestion.reason),
      e.last && h('p', { class: 'suave pequeno' }, 'Última vez: ', e.last.filter(s => s.type !== 'Warmup').map(medida).join(', ') || 'solo calentamiento'),
      e.sets.length > 0 && listaSeries(e, s => [
        boton('editar', `Corregir la serie ${s.position} de`, () => corregir(e, s, ruta + base, refrescar, yo)), boton('borrar', `Borrar la serie ${s.position} de`, hacer('DELETE', `${base}/series/${s.id}`))])),
    h('div', { class: 'relleno' }, formularioSerie(sesion, e, ruta + base, refrescar, yo)));
}

const listaSeries = (e, botones) => h('ol', { class: 'series' }, e.sets.map(s => h('li', { class: ['Warmup', 'Approach'].includes(s.type) && 'previa' },
  h('span', { class: 'numero' }, s.position), h('span', { class: 'dato' }, medida(s)), s.type !== 'Working' && h('span', { class: 'etiqueta' }, SERIES[s.type]), s.effort && h('span', { class: 'suave' }, esfuerzo(s.effort)), s.notes && h('span', { class: 'suave' }, s.notes),
  botones && h('span', { class: 'fin' }, botones(s)))));

function camposSerie(e, v, yo) {
  const porTiempo = e.loadType === 'Time', corporal = e.loadType === 'Bodyweight';
  return h('div', { class: 'campos' },
    campo(corporal ? 'Lastre' : porTiempo ? 'Peso (opcional)' : 'Peso', h('span', { class: 'junto' }, h('input', { name: 'peso', inputmode: 'decimal', autocomplete: 'off', required: !corporal && !porTiempo, placeholder: corporal ? '0' : '', value: v.peso ?? '' }),
      lista({ name: 'unidad', 'aria-label': 'Unidad' }, UNIDADES, v.unidad ?? yo.preferredUnit))),
    porTiempo ? campo('Tiempo', h('input', { name: 'tiempo', required: true, autocomplete: 'off', placeholder: '1:00', value: v.tiempo ?? '' })) : campo('Repeticiones', h('input', { name: 'reps', inputmode: 'numeric', required: true, autocomplete: 'off', pattern: '[0-9]+', value: v.reps ?? '' })),
    campo('Esfuerzo (opcional)', h('span', { class: 'junto' }, h('input', { name: 'esfuerzo', inputmode: 'decimal', autocomplete: 'off', value: v.esfuerzo ?? '' }), lista({ name: 'escala', 'aria-label': 'Escala de esfuerzo' }, { Rir: 'RIR', Rpe: 'RPE' }, v.escala ?? localStorage.getItem('escala') ?? 'Rir'))),
    campo('Tipo', lista({ name: 'tipo' }, SERIES, v.tipo)));
}

function leerSerie(datos) {
  const kilos = leerNumero(datos.get('peso'), 'El peso'), grado = leerNumero(datos.get('esfuerzo'), 'El esfuerzo');
  if (grado !== null) localStorage.setItem('escala', datos.get('escala'));
  return {
    type: datos.get('tipo'), weight: kilos === null ? null : { value: kilos, unit: datos.get('unidad') }, reps: datos.has('reps') ? Number(datos.get('reps')) : null,
    seconds: datos.has('tiempo') ? leerTiempo(datos.get('tiempo')) : null, effort: grado === null ? null : { value: grado, scale: datos.get('escala') }, notes: datos.get('notas') || null
  };
}

const escrito = valor => valor === null || valor === undefined ? '' : String(valor).replace('.', ',');

function formularioSerie(sesion, e, ruta, refrescar, yo) {
  const previa = e.sets.at(-1), consejo = e.suggestion;
  const punto = previa ?? (consejo && { weight: consejo.weight, reps: consejo.reps, seconds: consejo.holdSeconds });
  const valores = borradores.get(e.id) ?? { peso: escrito(punto?.weight?.value || null), unidad: punto?.weight?.unit, reps: punto?.reps, tiempo: punto?.seconds ? tiempo(punto.seconds) : '', tipo: previa?.type };
  const formulario = h('form', {
    'aria-label': `Nueva serie de ${e.name}`,
    oninput: () => borradores.set(e.id, Object.fromEntries(new FormData(formulario))),
    onsubmit: async evento => {
      evento.preventDefault();
      const boton = formulario.querySelector('button');
      boton.disabled = true;
      try {
        const nueva = await api('POST', ruta + '/series', leerSerie(new FormData(formulario)));
        borradores.delete(e.id);
        refrescar(nueva);
        // En una superserie se descansa al acabar la ronda, no entre ejercicios.
        const grupo = sesion.entries.filter(x => x.superset && x.superset === e.superset);
        if (grupo.length === 0 || grupo.at(-1).id === e.id) empezarDescanso(e.target?.restSeconds ?? 90);
        document.getElementById('anotar-' + e.id)?.focus({ preventScroll: true });
      } catch (error) { avisar(error.message, true); boton.disabled = false; }
    }
  }, camposSerie(e, valores, yo), h('div', { class: 'fila' }, h('button', { id: 'anotar-' + e.id, class: 'principal' }, 'Anotar serie')));
  return formulario;
}

function corregir(e, s, ruta, refrescar, yo) {
  dialogo({
    titulo: `Serie ${s.position} de ${e.name}`, boton: 'Guardar',
    cuerpo: [camposSerie(e, { peso: escrito(s.weight?.value), unidad: s.weight?.unit, reps: s.reps, tiempo: s.seconds ? tiempo(s.seconds) : '', esfuerzo: escrito(s.effort?.value), escala: s.effort?.scale, tipo: s.type }, yo),
      campo('Nota', h('input', { name: 'notas', maxlength: 300, value: s.notes ?? '' }))],
    enviar: async datos => refrescar(await api('PUT', `${ruta}/series/${s.id}`, leerSerie(datos)))
  });
}

const anotar = (e, base, ruta, refrescar) => dialogo({
  titulo: `Notas de ${e.name}`, boton: 'Guardar', cuerpo: campo('Notas', h('textarea', { name: 'notas', maxlength: 500, value: e.notes ?? '' })),
  enviar: async datos => refrescar(await api('PUT', `${ruta}${base}/notas`, { notes: datos.get('notas') || null }))
});

const describir = (s, refrescar) => dialogo({
  titulo: 'Nombre y notas', boton: 'Guardar', cuerpo: [campo('Nombre', h('input', { name: 'nombre', required: true, maxlength: 100, value: s.name })), campo('Notas', h('textarea', { name: 'notas', maxlength: 2000, value: s.notes ?? '' }))],
  enviar: async datos => refrescar(await api('PUT', `/sesiones/${s.id}`, { name: datos.get('nombre'), notes: datos.get('notas') || null }))
});

const agrupar = (s, refrescar) => dialogo({
  titulo: 'Hacer una superserie', boton: 'Agrupar',
  cuerpo: [h('p', { class: 'suave' }, 'Marca los ejercicios que haces seguidos, sin descansar entre ellos.'), s.entries.map(e => h('label', { class: 'linea' }, h('input', { type: 'checkbox', name: 'ejercicio', value: e.id }), e.name))],
  enviar: async datos => refrescar(await api('POST', `/sesiones/${s.id}/superseries`, { entries: datos.getAll('ejercicio') }))
});

function terminar(s) {
  const inicio = new Date(s.startedAt), pasado = Date.now() - inicio > 6 * 36e5;
  const fin = h('input', { type: 'datetime-local', name: 'fin', required: true, value: paraCampo(pasado ? new Date(inicio.getTime() + 36e5) : new Date()) });
  const propuesta = fin.value;
  dialogo({
    titulo: 'Terminar el entrenamiento', boton: 'Terminar', cuerpo: [campo('Hora de fin', fin), h('p', { class: 'suave pequeno' }, 'Los ejercicios sin series se quedan en la sesión, pero no cuentan.')],
    enviar: async datos => {
      // Sin cambiar la hora propuesta se envía vacía: el campo pierde los segundos y podría quedar antes del inicio.
      const elegida = datos.get('fin');
      await api('POST', `/sesiones/${s.id}/terminar`, { finishedAt: !pasado && elegida === propuesta ? null : deCampo(elegida) });
      pararDescanso();
      borradores.clear();
      location.hash = `#/historial/${s.id}`;
    }
  });
}

// ---------- Historial ----------

const PAGINA = 20;

export async function paginaHistorial(pintar) {
  const contenido = h('ul', { class: 'panel lista' }), mas = h('button', { onclick: accion(() => cargar()) }, 'Ver más');
  let vistas = 0;
  async function cargar() {
    const sesiones = await api('GET', `/sesiones?desde=${vistas}&cuantas=${PAGINA}`);
    vistas += sesiones.length;
    mas.hidden = sesiones.length < PAGINA;
    contenido.append(...sesiones.map(s => h('li', {}, h('a', { class: 'fila-enlace', href: `#/historial/${s.id}` },
      h('div', { class: 'crece' }, h('strong', {}, s.name), ' ', s.status === 'Cancelled' && h('span', { class: 'etiqueta' }, 'Cancelada'), h('div', { class: 'suave pequeno' }, s.exercises.join(', ') || 'Sin ejercicios')),
      h('div', { class: 'suave' }, fecha(s.startedAt), h('div', { class: 'pequeno' }, `${s.sets} series`))))));
  }
  await cargar();
  pintar(h('h1', { class: 'titular' }, 'Historial'), vistas === 0 ? vacio('pesa', h('p', {}, 'Aquí aparecerán tus entrenamientos terminados.'), h('a', { class: 'boton', href: '#/entrenar' }, 'Entrenar')) : contenido, h('div', {}, mas));
}

export async function paginaSesion(pintar, id) {
  const s = await api('GET', `/sesiones/${id}`);
  if (s.status === 'InProgress') { location.hash = '#/entrenar'; return; }
  const nuevos = s.records.filter(r => r.previous !== null);
  pintar(h('a', { href: '#/historial' }, 'Todas las sesiones'),
    h('div', { class: 'fila' }, h('div', { class: 'crece' }, h('h1', {}, s.name), h('p', { class: 'suave' }, `${fecha(s.startedAt)}, de ${hora(s.startedAt)} a ${hora(s.finishedAt)}`)),
      s.status === 'Cancelled' ? h('span', { class: 'etiqueta' }, 'Cancelada') : h('button', { onclick: () => reabrir(s) }, 'Reabrir para corregir')),
    nuevos.length > 0 && h('div', { class: 'panel relleno bloque' }, h('h2', {}, icono('trofeo'), nuevos.length === 1 ? ' Un récord nuevo' : ` ${nuevos.length} récords nuevos`),
      h('ul', { class: 'series' }, nuevos.map(r => h('li', {}, h('span', { class: 'dato' }, nombreRecord(r)), `${valorRecord(r)}, antes ${valorRecord(r, r.previous)}`)))),
    cifras(['Duración', minutos(s)], ['Volumen', numero(s.volume, 0), UNIDADES[s.unit]], ['Series', String(s.entries.reduce((n, e) => n + e.sets.length, 0))]),
    s.muscles.length > 0 && h('p', { class: 'suave' }, 'Volumen por músculo: ', s.muscles.map(m => `${MUSCULOS[m.muscle].toLowerCase()} ${numero(m.volume, 0)} ${UNIDADES[s.unit]}`).join(', ')),
    s.notes && h('p', {}, s.notes),
    s.entries.map(e => h('section', { class: `panel relleno bloque ejercicio ${e.superset ? 'unido' : ''}` },
      h('div', { class: 'fila' }, h('h2', { class: 'crece' }, h('a', { href: `#/ejercicios/${e.exerciseId}` }, e.name)), e.superset && h('span', { class: 'etiqueta fuerte' }, `Superserie ${e.superset}`), e.volume > 0 && h('span', { class: 'suave' }, `${numero(e.volume, 0)} ${UNIDADES[s.unit]}`)),
      e.notes && h('p', {}, e.notes), e.sets.length ? listaSeries(e) : h('p', { class: 'suave' }, 'Sin series.'))));
}

const reabrir = s => dialogo({
  titulo: 'Reabrir la sesión', boton: 'Reabrir', cuerpo: [h('p', { class: 'suave' }, 'Sus récords dejan de contar hasta que la termines otra vez.'), campo('Motivo', h('input', { name: 'motivo', required: true, maxlength: 300, placeholder: 'Anoté mal un peso' }))],
  enviar: async datos => { await api('POST', `/sesiones/${s.id}/reabrir`, { reason: datos.get('motivo') }); location.hash = '#/entrenar'; }
});

// ---------- Rutinas ----------

export async function paginaRutinas(pintar) {
  const rutinas = await api('GET', '/rutinas');
  pintar(h('div', { class: 'fila' }, h('h1', { class: 'crece titular' }, 'Rutinas'), h('a', { class: 'boton', href: '#/rutinas/nueva' }, icono('mas'), 'Nueva rutina')),
    rutinas.length === 0 ? vacio('pesa', h('p', {}, 'Prepara una rutina, como empuje, tirón y pierna, para empezar cada día con los ejercicios y objetivos puestos.'))
      : h('div', { class: 'fichas' }, rutinas.map(r => h('div', { class: 'panel' },
        h('div', { class: 'bloque' }, h('h2', {}, r.name), r.notes && h('p', { class: 'suave' }, r.notes),
          h('ul', { class: 'series' }, r.exercises.map(e => h('li', {}, h('span', { class: 'crece' }, e.name, e.archived && ' (archivado)'), h('span', { class: 'fin suave pequeno' }, objetivo(e.target)))))),
        h('div', { class: 'fila' }, h('a', { class: 'boton', href: `#/rutinas/${r.id}` }, 'Editar'),
          h('button', { class: 'enlace', onclick: () => confirmar('Borrar la rutina', `Se borra «${r.name}». Lo que ya entrenaste con ella se conserva.`, 'Borrar', async () => { await api('DELETE', `/rutinas/${r.id}`); await paginaRutinas(pintar); }) }, 'Borrar'))))));
}

export async function paginaRutina(pintar, id) {
  const actual = id === 'nueva' ? null : (await api('GET', '/rutinas')).find(r => r.id === id);
  if (id !== 'nueva' && !actual) throw new Error('La rutina no existe.');
  let filas = actual?.exercises.map(e => ({ id: e.exerciseId, nombre: e.name, carga: e.loadType, superserie: e.superset ?? '', series: e.target.sets, minimo: e.target.repMin ?? 8, maximo: e.target.repMax ?? 12, tiempo: e.target.holdSeconds ? tiempo(e.target.holdSeconds) : '1:00', descanso: tiempo(e.target.restSeconds) })) ?? [];
  const zona = h('div', { class: 'bloque' }), error = h('p', { class: 'error', role: 'alert' });
  const mover = (i, paso) => { [filas[i], filas[i + paso]] = [filas[i + paso], filas[i]]; dibujar(); };
  const entrada = (f, clave, texto, atributos = {}) => campo(texto, h('input', { value: String(f[clave]), required: true, autocomplete: 'off', oninput: evento => { f[clave] = evento.target.value; }, ...atributos }));
  const entero = { inputmode: 'numeric', pattern: '[0-9]+' };
  function dibujar() {
    zona.replaceChildren(...filas.map((f, i) => h('section', { class: 'panel relleno bloque' },
      h('div', { class: 'fila' }, h('h2', { class: 'crece' }, f.nombre), h('div', {},
        h('button', { type: 'button', class: 'solo', 'aria-label': `Subir ${f.nombre}`, disabled: i === 0, onclick: () => mover(i, -1) }, icono('subir')),
        h('button', { type: 'button', class: 'solo', 'aria-label': `Bajar ${f.nombre}`, disabled: i === filas.length - 1, onclick: () => mover(i, 1) }, icono('bajar')),
        h('button', { type: 'button', class: 'solo', 'aria-label': `Quitar ${f.nombre}`, onclick: () => { filas.splice(i, 1); dibujar(); } }, icono('borrar')))),
      h('div', { class: 'campos' }, entrada(f, 'series', 'Series', entero), f.carga === 'Time' ? entrada(f, 'tiempo', 'Tiempo') : [entrada(f, 'minimo', 'Rep. mínimas', entero), entrada(f, 'maximo', 'Rep. máximas', entero)],
        entrada(f, 'descanso', 'Descanso'), campo('Superserie', lista({ onchange: evento => { f.superserie = evento.target.value; } }, { '': 'No', 1: 'Grupo 1', 2: 'Grupo 2', 3: 'Grupo 3', 4: 'Grupo 4' }, String(f.superserie)))))),
      ...(filas.length === 0 ? [vacio('pesa', h('p', {}, 'Añade los ejercicios en el orden en que los haces.'))] : []));
  }
  dibujar();
  pintar(h('a', { href: '#/rutinas' }, 'Todas las rutinas'), h('h1', {}, actual ? actual.name : 'Nueva rutina'),
    h('form', {
      onsubmit: async evento => {
        evento.preventDefault();
        const datos = new FormData(evento.target), boton = evento.target.querySelector('[type=submit]');
        boton.disabled = true;
        error.textContent = '';
        try {
          const exercises = filas.map(f => ({ exerciseId: f.id, superset: f.superserie ? Number(f.superserie) : null, target: {
            sets: Number(f.series), restSeconds: leerTiempo(f.descanso, 'El descanso') ?? 0, ...(f.carga === 'Time' ? { holdSeconds: leerTiempo(f.tiempo) } : { repMin: Number(f.minimo), repMax: Number(f.maximo) }) } }));
          await api(actual ? 'PUT' : 'POST', '/rutinas' + (actual ? `/${id}` : ''), { name: datos.get('nombre'), notes: datos.get('notas') || null, exercises });
          location.hash = '#/rutinas';
        } catch (e) { error.textContent = e.message; } finally { boton.disabled = false; }
      }
    }, h('div', { class: 'panel relleno bloque' }, campo('Nombre', h('input', { name: 'nombre', required: true, maxlength: 100, placeholder: 'Empuje', value: actual?.name ?? '' })), campo('Notas (opcional)', h('input', { name: 'notas', maxlength: 1000, value: actual?.notes ?? '' }))),
      zona, error, h('div', { class: 'fila' }, h('button', { type: 'button', onclick: accion(() => elegirEjercicio(async e => {
        filas.push({ id: e.id, nombre: e.name, carga: e.loadType, superserie: '', series: 3, minimo: 8, maximo: 12, tiempo: '1:00', descanso: '1:30' });
        dibujar();
      })) }, icono('mas'), 'Añadir ejercicio'), h('button', { type: 'submit', class: 'principal' }, 'Guardar rutina'))));
}

// ---------- Ejercicios ----------

export async function paginaEjercicios(pintar) {
  const todos = await api('GET', '/ejercicios?archivados=true');
  const cuerpo = h('div');
  const buscador = h('input', { type: 'search', placeholder: 'Buscar', 'aria-label': 'Buscar ejercicio', oninput: () => dibujar() });
  const musculo = lista({ 'aria-label': 'Músculo', onchange: () => dibujar() }, { '': 'Todos los músculos', ...MUSCULOS });
  const origen = lista({ 'aria-label': 'Origen', onchange: () => dibujar() }, { '': 'Catálogo y propios', propios: 'Solo los míos', archivados: 'Archivados' });
  const recargar = () => paginaEjercicios(pintar);
  const cambiar = (e, orden) => accion(async () => { await api('POST', `/ejercicios/${e.id}/${orden}`, {}); await recargar(); });
  function dibujar() {
    const texto = buscador.value.trim().toLowerCase();
    const vistos = todos.filter(e => e.name.toLowerCase().includes(texto) && (!musculo.value || e.primaryMuscle === musculo.value || e.secondaryMuscles.includes(musculo.value))
      && (origen.value === 'archivados' ? e.archived : !e.archived && (origen.value !== 'propios' || !e.global)));
    cuerpo.replaceChildren(vistos.length === 0 ? vacio('pesa', h('p', {}, 'Ningún ejercicio coincide.')) : tabla(['Ejercicio', 'Músculos', 'Equipo', 'Movimiento', ''], vistos.map(e => h('tr', {},
      h('td', {}, h('a', { href: `#/ejercicios/${e.id}` }, e.name), !e.global && [' ', h('span', { class: 'etiqueta' }, 'Propio')]),
      h('td', {}, MUSCULOS[e.primaryMuscle], e.secondaryMuscles.length > 0 && h('div', { class: 'suave pequeno' }, e.secondaryMuscles.map(m => MUSCULOS[m]).join(', '))),
      h('td', {}, EQUIPOS[e.equipment]), h('td', {}, PATRONES[e.pattern]),
      h('td', { class: 'acciones' }, !e.global && (e.archived ? h('button', { class: 'enlace', onclick: cambiar(e, 'recuperar') }, 'Recuperar')
        : [h('button', { class: 'enlace', onclick: () => editarEjercicio(e, recargar) }, 'Editar'), h('button', { class: 'enlace', onclick: cambiar(e, 'archivar') }, 'Archivar')]))))));
  }
  dibujar();
  pintar(h('div', { class: 'fila' }, h('h1', { class: 'crece titular' }, 'Ejercicios'), h('button', { class: 'principal', onclick: () => editarEjercicio(null, recargar) }, icono('mas'), 'Nuevo ejercicio')),
    h('div', { class: 'fila' }, h('div', { class: 'crece' }, buscador), h('div', { class: 'crece corto' }, musculo), h('div', { class: 'crece corto' }, origen)), cuerpo);
}

function editarEjercicio(e, alGuardar) {
  dialogo({
    titulo: e ? 'Editar ejercicio' : 'Nuevo ejercicio', boton: 'Guardar',
    cuerpo: [campo('Nombre', h('input', { name: 'nombre', required: true, maxlength: 100, value: e?.name ?? '' })),
      h('div', { class: 'campos' }, campo('Músculo principal', lista({ name: 'musculo' }, MUSCULOS, e?.primaryMuscle)), campo('Equipo', lista({ name: 'equipo' }, EQUIPOS, e?.equipment)),
        campo('Movimiento', lista({ name: 'patron' }, PATRONES, e?.pattern)), campo('Cómo se mide', lista({ name: 'carga' }, CARGAS, e?.loadType))),
      h('details', { open: e?.secondaryMuscles.length > 0 }, h('summary', {}, 'Músculos secundarios'), h('div', { class: 'campos' }, Object.entries(MUSCULOS).map(([v, t]) => h('label', { class: 'linea' }, h('input', { type: 'checkbox', name: 'secundario', value: v, checked: e?.secondaryMuscles.includes(v) ?? false }), t))))],
    enviar: async datos => {
      await api(e ? 'PUT' : 'POST', '/ejercicios' + (e ? `/${e.id}` : ''), { name: datos.get('nombre'), primaryMuscle: datos.get('musculo'), secondaryMuscles: datos.getAll('secundario'), equipment: datos.get('equipo'), pattern: datos.get('patron'), loadType: datos.get('carga') });
      await alGuardar();
    }
  });
}

export async function paginaEjercicio(pintar, id) {
  const { exercise: e, unit, points, records, suggestion } = await api('GET', `/ejercicios/${id}/evolucion`);
  const u = UNIDADES[unit], enPeso = v => `${numero(v)} ${u}`;
  const medidas = [['oneRepMax', '1RM estimado', enPeso], ['maxWeight', 'Peso máximo', enPeso], ['volume', 'Volumen por sesión', v => `${numero(v, 0)} ${u}`], ['maxReps', 'Más repeticiones en una serie', v => `${numero(v, 0)} rep.`], ['longestHold', 'Más tiempo en una serie', tiempo]]
    .filter(([clave]) => points.some(p => p[clave] > 0));
  const zona = h('div', { class: 'panel relleno' });
  const elegir = clave => { const [, titulo, formato] = medidas.find(m => m[0] === clave); zona.replaceChildren(linea(titulo, points.filter(p => p[clave] !== null).map(p => ({ fecha: p.date, valor: p[clave] })), formato)); };
  if (medidas.length) elegir(medidas[0][0]);
  const vigentes = records.filter((r, i) => records.findIndex(x => x.kind === r.kind) === i);
  pintar(h('a', { href: '#/ejercicios' }, 'Todos los ejercicios'),
    h('div', {}, h('h1', {}, e.name), h('p', { class: 'suave' }, [MUSCULOS[e.primaryMuscle], EQUIPOS[e.equipment], PATRONES[e.pattern]].join(' · '))),
    points.length === 0 ? vacio('pesa', h('p', {}, 'Cuando termines un entrenamiento con este ejercicio verás aquí tu evolución.')) : [
      suggestion && h('p', { class: 'consejo' }, h('strong', {}, 'La próxima vez: ', suggestion.holdSeconds ? tiempo(suggestion.holdSeconds) : `${suggestion.weight?.value > 0 ? peso(suggestion.weight) + ' × ' : ''}${suggestion.reps}`), '. ', suggestion.reason),
      cifras(...vigentes.map(r => [RECORDS[r.kind], valorRecord(r)])),
      medidas.length > 1 && h('div', { class: 'fila' }, h('div', { class: 'crece corto' }, lista({ 'aria-label': 'Qué comparar', onchange: evento => elegir(evento.target.value) }, Object.fromEntries(medidas.map(([c, t]) => [c, t]))))),
      zona,
      tabla(['Sesión', ...medidas.map(m => m[1])], points.toReversed().map(p => h('tr', {}, h('td', {}, h('a', { href: `#/historial/${p.sessionId}` }, fecha(p.date))), medidas.map(([clave, , formato]) => h('td', {}, p[clave] ? formato(p[clave]) : '—')))))]);
}

// ---------- Récords ----------

export async function paginaRecords(pintar) {
  const { current, history } = await api('GET', '/records');
  const origen = r => r.exerciseId ? `#/historial/${r.sourceId}` : `#/correr/${r.sourceId}`;
  const correr = current.filter(r => !r.exerciseId), ejercicios = [...Map.groupBy(current.filter(r => r.exerciseId), r => r.exerciseId).values()];
  pintar(h('h1', { class: 'titular' }, 'Récords'), current.length === 0 ? vacio('trofeo', h('p', {}, 'Tus mejores marcas aparecerán al terminar un entrenamiento o apuntar una carrera.')) : [
    correr.length > 0 && h('section', { class: 'panel relleno bloque' }, h('h2', {}, 'Running'), cifras(...correr.map(r => [RECORDS[r.kind], h('a', { href: origen(r) }, valorRecord(r))]))),
    ejercicios.length > 0 && h('div', { class: 'fichas' }, ejercicios.map(rs => h('section', { class: 'panel' }, h('h2', {}, h('a', { href: `#/ejercicios/${rs[0].exerciseId}` }, rs[0].exerciseName)), cifras(...rs.map(r => [RECORDS[r.kind], valorRecord(r)]))))),
    h('h2', {}, 'Cómo has ido mejorando'),
    tabla(['Fecha', 'Marca', 'Valor', 'Antes'], history.map(r => h('tr', {}, h('td', {}, h('a', { href: origen(r) }, fecha(r.achievedAt))), h('td', {}, nombreRecord(r)), h('td', { class: 'clave' }, valorRecord(r)), h('td', {}, r.previous === null ? 'Primera marca' : valorRecord(r, r.previous)))))]);
}

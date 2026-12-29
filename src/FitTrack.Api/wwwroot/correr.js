// Carreras a mano y desde Strava.
import { h, icono, vacio, api, avisar, accion, dialogo, confirmar, campo, lista, tabla, cifras, numero, fecha, hora, tiempo, leerTiempo, leerNumero, paraCampo, deCampo, CARRERAS } from './base.js';

const VUELTAS = {
  'strava-conectado': ['Strava conectado.', false], 'strava-cancelado': ['No se ha conectado Strava.', false], 'strava-error': ['No se ha podido conectar con Strava. Prueba otra vez.', true],
  'strava-sin-permiso': ['Strava no ha dado permiso para leer tus actividades. Conéctala de nuevo y deja marcada esa casilla.', true]
};
const PAGINA = 20;
const ritmo = segundos => `${tiempo(segundos)} /km`;
const km = metros => numero(metros / 1000, 2);

export async function paginaCorrer(pintar, vuelta) {
  if (VUELTAS[vuelta]) {
    history.replaceState(null, '', '#/correr');
    avisar(...VUELTAS[vuelta]);
  }
  const [strava, primeras] = await Promise.all([api('GET', '/strava'), api('GET', `/carreras?cuantas=${PAGINA}`)]);
  const recargar = () => paginaCorrer(pintar);
  const cuerpo = h('ul', { class: 'panel lista' });
  const anadir = carreras => cuerpo.append(...carreras.map(c => h('li', {}, h('a', { class: 'fila-enlace', href: `#/correr/${c.id}` },
    h('div', { class: 'crece' }, h('strong', {}, c.title), ' ', h('span', { class: 'etiqueta' }, CARRERAS[c.type]), h('div', { class: 'suave pequeno' }, fecha(c.startedAt), c.source === 'Strava' && ' · Strava')),
    h('div', {}, h('strong', {}, `${km(c.meters)} km`), h('div', { class: 'suave pequeno' }, `${tiempo(c.seconds)} · ${ritmo(c.paceSeconds)}`))))));
  let vistas = primeras.length;
  const mas = h('button', { hidden: vistas < PAGINA, onclick: accion(async () => { const otras = await api('GET', `/carreras?desde=${vistas}&cuantas=${PAGINA}`); vistas += otras.length; mas.hidden = otras.length < PAGINA; anadir(otras); }) }, 'Ver más');
  anadir(primeras);
  pintar(h('div', { class: 'fila' }, h('h1', { class: 'crece titular' }, 'Correr'), h('button', { class: 'principal', onclick: () => editar(null, recargar) }, icono('mas'), 'Apuntar carrera')),
    panelStrava(strava, recargar), primeras.length === 0 ? vacio('correr', h('p', {}, 'Apunta tu primera carrera', strava.available && ' o conecta Strava para traer las que ya tienes', '.')) : cuerpo, h('div', {}, mas));
  // Al entrar se trae lo nuevo, como mucho una vez por hora.
  if (strava.connected && (!strava.lastSyncAt || Date.now() - new Date(strava.lastSyncAt) > 36e5)) {
    try { const r = await api('POST', '/strava/sincronizar', {}); if (location.hash === '#/correr') { contar(r); await recargar(); } } catch (e) { avisar(e.message, true); }
  }
}

function contar(r) {
  const partes = [r.imported && `${r.imported} nueva${r.imported === 1 ? '' : 's'}`, r.updated && `${r.updated} actualizada${r.updated === 1 ? '' : 's'}`, r.skipped && `${r.skipped} sin datos válidos`].filter(Boolean);
  avisar((partes.length ? `Strava: ${partes.join(', ')}.` : 'Strava: todo al día.') + (r.rateLimited ? ' Strava ha limitado las peticiones: el resto llegará en la próxima.' : ''));
}

function panelStrava(s, recargar) {
  if (!s.available) return null;
  return h('div', { class: 'panel relleno fila' }, h('div', { class: 'crece' }, h('strong', {}, 'Strava'), s.simulated && [' ', h('span', { class: 'etiqueta' }, 'Datos de prueba')],
    h('div', { class: 'suave' }, !s.connected ? 'Trae tus carreras con sus parciales, sin apuntarlas a mano.' : s.lastSyncAt ? `Sincronizado el ${fecha(s.lastSyncAt)} a las ${hora(s.lastSyncAt)}` : 'Conectado. Falta la primera sincronización.')),
    s.connected ? [h('button', { onclick: accion(async () => { contar(await api('POST', '/strava/sincronizar', {})); await recargar(); }) }, icono('sincronizar'), 'Sincronizar'),
      h('button', { class: 'enlace', onclick: () => dialogo({
        titulo: 'Desconectar Strava', boton: 'Desconectar', peligro: true, cuerpo: [h('p', {}, 'FitTrack dejará de tener acceso a tu cuenta de Strava.'), h('label', { class: 'linea' }, h('input', { type: 'checkbox', name: 'borrar' }), 'Borrar también las carreras importadas')],
        enviar: async datos => { await api('DELETE', `/strava?borrarCarreras=${datos.has('borrar')}`); await recargar(); }
      }) }, 'Desconectar')]
      : h('button', { onclick: accion(async () => { location.href = (await api('POST', '/strava/conectar', {})).url; }) }, 'Conectar con Strava'));
}

export async function paginaCarrera(pintar, id) {
  const c = await api('GET', `/carreras/${id}`), propia = c.source === 'Manual';
  const mejor = Math.min(...c.splits.filter(s => s.meters >= 500).map(s => s.paceSeconds));
  pintar(h('a', { href: '#/correr' }, 'Todas las carreras'),
    h('div', { class: 'fila' }, h('div', { class: 'crece' }, h('h1', {}, c.title), h('p', { class: 'suave' }, `${CARRERAS[c.type]} · ${fecha(c.startedAt)} a las ${hora(c.startedAt)}`)),
      h('button', { onclick: () => editar(c, () => paginaCarrera(pintar, id)) }, icono('editar'), 'Editar'),
      h('button', { class: 'peligro', onclick: () => confirmar('Borrar la carrera', propia ? 'Dejará de contar para tus récords.' : 'Dejará de contar para tus récords y no volverá a importarse. En Strava seguirá igual.', 'Borrar', async () => { await api('DELETE', `/carreras/${id}`); location.hash = '#/correr'; }) }, 'Borrar')),
    cifras(['Distancia', km(c.meters), 'km'], ['Tiempo', tiempo(c.seconds)], ['Ritmo', tiempo(c.paceSeconds), '/km'], c.elevationGain !== null && ['Desnivel', numero(c.elevationGain, 0), 'm'],
      c.averageHeartRate && ['FC media', String(c.averageHeartRate), 'ppm'], c.maxHeartRate && ['FC máxima', String(c.maxHeartRate), 'ppm']),
    (c.heartRateZone || c.paceZone) && h('p', { class: 'suave' }, [c.heartRateZone && `Zona ${c.heartRateZone} de pulsaciones`, c.paceZone && `Zona ${c.paceZone} de ritmo`].filter(Boolean).join(' · ')),
    c.notes && h('p', {}, c.notes),
    c.externalActivityId && h('p', {}, h('a', { href: `https://www.strava.com/activities/${c.externalActivityId}`, target: '_blank', rel: 'noopener noreferrer' }, 'Ver en Strava')),
    c.splits.length > 0 && tabla(['Parcial', 'Distancia', 'Tiempo', 'Ritmo', 'FC media'], c.splits.map(s => h('tr', {}, h('td', {}, s.number), h('td', {}, `${km(s.meters)} km`), h('td', {}, tiempo(s.seconds)),
      h('td', { class: s.paceSeconds === mejor && 'clave' }, ritmo(s.paceSeconds), s.paceSeconds === mejor && ' (el más rápido)'), h('td', {}, s.averageHeartRate ?? '—')))));
}

function editar(c, alGuardar) {
  const medible = !c || c.source === 'Manual';
  const parciales = h('div', { class: 'bloque' });
  const parcial = (s = { meters: 1000 }) => {
    const fila = h('div', { class: 'partes' }, campo('Km', h('input', { name: 'pkm', inputmode: 'decimal', required: true, value: numero(s.meters / 1000, 3) })), campo('Tiempo', h('input', { name: 'ptiempo', required: true, placeholder: '5:00', value: s.seconds ? tiempo(s.seconds) : '' })),
      h('button', { type: 'button', class: 'solo', 'aria-label': 'Quitar parcial', onclick: () => fila.remove() }, icono('borrar')));
    return fila;
  };
  parciales.append(...(c?.splits ?? []).map(parcial));
  const texto = (nombre, valor, atributos) => h('input', { name: nombre, autocomplete: 'off', value: valor ?? '', ...atributos });
  dialogo({
    titulo: c ? 'Editar carrera' : 'Apuntar carrera', boton: 'Guardar',
    cuerpo: [h('div', { class: 'campos' }, campo('Título (opcional)', texto('titulo', c?.title, { maxlength: 150 })), campo('Tipo', lista({ name: 'tipo' }, CARRERAS, c?.type))),
      medible ? [campo('Cuándo empezó', texto('inicio', paraCampo(c ? new Date(c.startedAt) : new Date(Date.now() - 36e5)), { type: 'datetime-local', required: true })),
        h('div', { class: 'campos' }, campo('Distancia (km)', texto('km', c && numero(c.meters / 1000, 3).replace('.', ''), { inputmode: 'decimal', required: true })), campo('Tiempo', texto('tiempo', c && tiempo(c.seconds), { required: true, placeholder: '45:30' })),
          campo('Desnivel (m)', texto('desnivel', c?.elevationGain?.toString().replace('.', ','), { inputmode: 'decimal' })), campo('FC media', texto('media', c?.averageHeartRate, { inputmode: 'numeric' })), campo('FC máxima', texto('maxima', c?.maxHeartRate, { inputmode: 'numeric' }))),
        h('details', { open: c?.splits.length > 0 }, h('summary', {}, 'Parciales'), parciales, h('button', { type: 'button', class: 'enlace', onclick: () => parciales.append(parcial()) }, icono('mas'), 'Añadir parcial'))]
        : h('p', { class: 'suave' }, 'La distancia, el tiempo y las pulsaciones vienen de Strava: corrígelos allí.'),
      campo('Notas', h('textarea', { name: 'notas', maxlength: 2000, value: c?.notes ?? '' }))],
    enviar: async datos => {
      const [tiempos, distancias] = [datos.getAll('ptiempo'), datos.getAll('pkm')];
      const medidas = medible ? {
        startedAt: deCampo(datos.get('inicio')), meters: Math.round(leerNumero(datos.get('km'), 'La distancia') * 10000) / 10, seconds: leerTiempo(datos.get('tiempo')), elevationGain: leerNumero(datos.get('desnivel'), 'El desnivel'),
        averageHeartRate: leerNumero(datos.get('media'), 'La FC media'), maxHeartRate: leerNumero(datos.get('maxima'), 'La FC máxima'),
        splits: tiempos.map((t, i) => ({ meters: Math.round(leerNumero(distancias[i], 'El parcial') * 10000) / 10, seconds: leerTiempo(t, 'El parcial') }))
      } : { startedAt: c.startedAt, meters: c.meters, seconds: c.seconds };
      await api(c ? 'PUT' : 'POST', '/carreras' + (c ? `/${c.id}` : ''), { title: datos.get('titulo') || null, type: datos.get('tipo'), notes: datos.get('notas') || null, ...medidas });
      await alGuardar();
    }
  });
}

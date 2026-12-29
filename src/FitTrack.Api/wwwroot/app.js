// Panel de FitTrack: acceso, navegación, inicio y perfil.
import { h, icono, vacio, api, avisar, accion, campo, lista, cifras, numero, fechaCorta, tiempo, leerTiempo, leerNumero, valorRecord, nombreRecord, siCaduca, UNIDADES, MUSCULOS } from './base.js';
import { columnas, filas } from './graficos.js';
import { camino } from './camino.js';
import { paginaEntrenar, paginaHistorial, paginaSesion, paginaRutinas, paginaRutina, paginaEjercicios, paginaEjercicio, paginaRecords } from './gimnasio.js';
import { paginaCorrer, paginaCarrera } from './correr.js';

const raiz = document.getElementById('app');
const ACCESO = {
  'sin-permiso': 'Tu usuario no tiene acceso a FitTrack. Pide a tu administrador del SSO que te lo asigne.',
  error: 'No se ha podido entrar con el SSO. Prueba otra vez.'
};
const SECCIONES = [['', 'Inicio'], ['entrenar', 'Entrenar'], ['rutinas', 'Rutinas'], ['ejercicios', 'Ejercicios'], ['historial', 'Historial'], ['correr', 'Correr'], ['records', 'Récords']];
let yo = null, ultima = null, turno = 0;

function pintar(...contenido) {
  const llega = ultima !== location.hash; // La entrada se anima al cambiar de página, no al refrescarla.
  ultima = location.hash;
  const seccion = location.hash.split('/')[1] ?? '';
  const actual = destino => seccion === destino && 'page';
  raiz.replaceChildren(
    h('header', { class: 'cabecera' }, h('a', { class: 'marca', href: '#/' }, h('img', { src: 'icono.svg', alt: '' }), 'FitTrack'),
      h('nav', { 'aria-label': 'Principal' }, SECCIONES.map(([destino, texto]) => h('a', { href: '#/' + destino, 'aria-current': actual(destino) }, texto))),
      h('a', { href: '#/perfil', 'aria-current': actual('perfil') }, yo.name || 'Mi perfil'),
      h('button', { class: 'enlace', onclick: accion(async () => { await api('DELETE', '/sesion'); yo = null; pintarAcceso(); }) }, icono('salir'), 'Salir')),
    h('main', { class: llega && 'entra' }, contenido));
  if (llega) { scrollTo(0, 0); raiz.querySelector('nav [aria-current]')?.scrollIntoView({ block: 'nearest', inline: 'center' }); }
}

function pintarAcceso(mensaje = '') {
  document.querySelectorAll('dialog').forEach(d => d.close());
  raiz.replaceChildren(h('div', { class: 'acceso' }, h('div', {}, h('h1', {}, 'FitTrack'), h('p', { class: 'lema' }, 'Tu gimnasio y tus carreras, serie a serie y kilómetro a kilómetro.')),
    h('form', { onsubmit: evento => { evento.preventDefault(); location.href = '/api/sso/entrar'; } }, h('p', { class: 'error', role: 'alert' }, mensaje), h('button', { class: 'principal' }, 'Entrar con el SSO'))));
}

// La sesión dura poco a propósito. Si caduca a mitad, el SSO suele renovarla sin preguntar y se vuelve a la misma página.
siCaduca(() => {
  if (!yo) return;
  yo = null;
  sessionStorage.setItem('volver', location.hash);
  location.href = '/api/sso/entrar';
});

async function navegar() {
  const [, seccion = '', id] = location.hash.split('/').map(decodeURIComponent);
  if (seccion === 'acceso') {
    history.replaceState(null, '', location.pathname); // Recargar no debe repetir el mensaje.
    sessionStorage.removeItem('volver');
    if (!yo) return pintarAcceso(ACCESO[id] ?? ACCESO.error);
    avisar(ACCESO[id] ?? ACCESO.error, true);
  }
  if (!yo) return pintarAcceso();
  // Una página que tarda no debe tapar a la que se abrió después.
  const mio = ++turno, dibujar = (...contenido) => { if (mio === turno) pintar(...contenido); };
  const paginas = {
    '': () => paginaInicio(dibujar), entrenar: () => paginaEntrenar(dibujar, yo), rutinas: () => id ? paginaRutina(dibujar, id) : paginaRutinas(dibujar), ejercicios: () => id ? paginaEjercicio(dibujar, id) : paginaEjercicios(dibujar),
    historial: () => id ? paginaSesion(dibujar, id) : paginaHistorial(dibujar), correr: () => id && !id.startsWith('strava-') ? paginaCarrera(dibujar, id) : paginaCorrer(dibujar, id), records: () => paginaRecords(dibujar), perfil: () => paginaPerfil(dibujar)
  };
  try { await (paginas[seccion] ?? paginas[''])(); }
  catch (error) { if (yo) dibujar(vacio('pesa', h('p', {}, error.message), h('button', { onclick: navegar }, 'Reintentar'))); }
}

async function paginaInicio(pintar) {
  const [basicos, resumen, activa] = await Promise.all([api('GET', '/basicos'), api('GET', '/resumen?zona=' + encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone)), api('GET', '/sesiones/activa')]);
  const semana = resumen.weeks.at(-1), u = UNIDADES[resumen.unit], etiqueta = s => fechaCorta(s.monday + 'T00:00:00');
  const hayPesas = resumen.weeks.some(s => s.volume > 0), hayCarreras = resumen.weeks.some(s => s.kilometers > 0);
  pintar(camino(basicos), h('div', { class: 'fila' }, h('h1', { class: 'crece titular' }, 'Esta semana'), h('a', { class: 'boton', href: '#/correr' }, 'Apuntar carrera'), !activa && h('a', { class: 'boton', href: '#/entrenar' }, 'Entrenar')),
    activa && h('div', { class: 'panel relleno fila' }, h('div', { class: 'crece' }, h('strong', {}, activa.name), h('div', { class: 'suave' }, 'Entrenamiento en curso')), h('a', { class: 'boton', href: '#/entrenar' }, 'Seguir')),
    cifras(['Entrenamientos', String(semana.workouts)], ['Volumen', numero(semana.volume, 0), u], ['Carreras', String(semana.runs)], ['Distancia', numero(semana.kilometers), 'km']),
    !hayPesas && !hayCarreras && vacio('pesa', h('p', {}, 'Termina un entrenamiento o apunta una carrera y verás aquí tu progreso de las últimas ocho semanas.')),
    h('div', { class: 'dos' }, hayPesas && h('div', { class: 'panel relleno' }, columnas(`Volumen por semana, en ${u}`, resumen.weeks.map(s => ({ etiqueta: etiqueta(s), valor: s.volume })), u)),
      resumen.muscles.length > 0 && h('div', { class: 'panel relleno' }, filas('Por músculo, últimas cuatro semanas', resumen.muscles.map(m => ({ etiqueta: MUSCULOS[m.muscle], valor: m.volume })), u))),
    h('div', { class: 'dos reves' }, hayCarreras && h('div', { class: 'panel relleno' }, columnas('Kilómetros por semana', resumen.weeks.map(s => ({ etiqueta: etiqueta(s), valor: s.kilometers })), 'km')),
      resumen.recentRecords.length > 0 && h('div', { class: 'panel relleno bloque' }, h('h2', {}, 'Últimos récords'), h('ul', { class: 'series' }, resumen.recentRecords.map(r => h('li', {}, h('span', {}, nombreRecord(r)), h('strong', {}, valorRecord(r)), h('span', { class: 'fin suave pequeno' }, fechaCorta(r.achievedAt))))))));
}

async function paginaPerfil(pintar) {
  const p = await api('GET', '/perfil');
  const zonas = (nombre, valores, ejemplo) => h('div', { class: 'campos' }, [0, 1, 2, 3].map(i => campo(`De la zona ${i + 1} a la ${i + 2}`, h('input', { name: nombre, autocomplete: 'off', placeholder: ejemplo[i], value: valores?.[i] ?? '' }))));
  const leer = (datos, nombre, convertir, titulo) => {
    const textos = datos.getAll(nombre).map(t => t.trim());
    if (textos.every(t => !t)) return null;
    if (textos.some(t => !t)) throw new Error(`Rellena los cuatro límites de ${titulo}, o déjalos todos vacíos.`);
    return textos.map(convertir);
  };
  const error = h('p', { class: 'error', role: 'alert' });
  pintar(h('h1', { class: 'titular' }, 'Mi perfil'), h('p', { class: 'suave' }, 'Tu nombre, tu correo y tu contraseña se gestionan en el SSO.'),
    h('form', {
      onsubmit: async evento => {
        evento.preventDefault();
        const datos = new FormData(evento.target), boton = evento.target.querySelector('[type=submit]');
        boton.disabled = true;
        error.textContent = '';
        try {
          const kilos = leerNumero(datos.get('peso'), 'El peso corporal');
          await api('PUT', '/perfil', { preferredUnit: datos.get('unidad'), bodyWeight: kilos === null ? null : { value: kilos, unit: datos.get('unidadPeso') },
            heartRateZones: leer(datos, 'fc', t => leerNumero(t, 'La zona'), 'pulsaciones'), paceZones: leer(datos, 'ritmo', t => leerTiempo(t, 'La zona'), 'ritmo') });
          yo.preferredUnit = datos.get('unidad');
          avisar('Perfil guardado.');
        } catch (e) { error.textContent = e.message; } finally { boton.disabled = false; }
      }
    }, h('div', { class: 'panel relleno bloque' }, h('div', { class: 'campos' }, campo('Ver los pesos en', lista({ name: 'unidad' }, { Kg: 'Kilogramos', Lb: 'Libras' }, p.preferredUnit)),
      campo('Peso corporal (opcional)', h('span', { class: 'junto' }, h('input', { name: 'peso', inputmode: 'decimal', autocomplete: 'off', value: p.bodyWeight ? String(p.bodyWeight.value).replace('.', ',') : '' }), lista({ name: 'unidadPeso', 'aria-label': 'Unidad' }, UNIDADES, p.bodyWeight?.unit ?? p.preferredUnit))))),
      h('div', { class: 'panel relleno bloque' }, h('h2', {}, 'Zonas de pulsaciones'), h('p', { class: 'suave' }, 'Pulsaciones por minuto a las que cambias de zona, de menor a mayor.'), zonas('fc', p.heartRateZones, ['120', '140', '160', '175'])),
      h('div', { class: 'panel relleno bloque' }, h('h2', {}, 'Zonas de ritmo'), h('p', { class: 'suave' }, 'Minutos por kilómetro, del más lento al más rápido.'), zonas('ritmo', p.paceZones?.map(tiempo), ['6:00', '5:30', '5:00', '4:30'])),
      error, h('div', {}, h('button', { type: 'submit', class: 'principal' }, 'Guardar'))));
}

window.addEventListener('hashchange', navegar);
window.addEventListener('recargar', navegar);
try {
  yo = await api('GET', '/sesion');
  const volver = sessionStorage.getItem('volver');
  sessionStorage.removeItem('volver');
  if (volver) history.replaceState(null, '', volver);
} catch { /* Sin sesión: se ofrece entrar. */ }
await navegar();

// El camino de los básicos: cada levantamiento es un disco que rueda por la línea de sus pesos, desde la primera sesión hasta hoy.
// Al terminar queda como gráfico, y se recorre con el ratón, el dedo o las flechas.
import { h, svg, icono, numero, fechaCorta, UNIDADES } from './base.js';

const CORTOS = { 'Sentadilla trasera con barra': 'Sentadilla', 'Press de banca con barra': 'Banca', 'Peso muerto convencional': 'Peso muerto', 'Press militar con barra': 'Militar', 'Remo con barra': 'Remo' };
const DURACION = 6000, RADIO = 14, TRAMOS = 12, ALTO_NOMBRE = 19;
let vista = false; // Se anima al abrir la aplicación; al volver al inicio, no.

/** Progreso inventado, para enseñar la animación a quien aún no tiene historial. Se rotula siempre como ejemplo. */
function ejemplo() {
  const dia = 864e5, lifts = [['Sentadilla trasera con barra', 60, 2.5], ['Press de banca con barra', 45, 1.4], ['Peso muerto convencional', 80, 3.2], ['Press militar con barra', 30, .8]].map(([name, inicio, paso], j) => {
    let mejor = 0;
    return { name, points: Array.from({ length: 14 }, (_, i) => {
      const weight = Math.round((inicio + paso * i - (i % 5 === 4 ? paso * 2.5 : 0)) / 2.5) * 2.5, isRecord = weight > mejor;
      mejor = Math.max(mejor, weight);
      return { date: new Date(Date.now() - (13 - i) * 8 * dia - j * dia).toISOString(), weight, isRecord };
    }) };
  });
  return { unit: 'Kg', lifts };
}

/** Curva que pasa por todos los puntos sin inventar subidas ni bajadas entre ellos (Fritsch-Carlson). Devuelve muestras con su distancia recorrida. */
function trazar(puntos) {
  const n = puntos.length, pendiente = [], tangente = [];
  for (let i = 0; i < n - 1; i++) pendiente.push((puntos[i + 1].y - puntos[i].y) / (puntos[i + 1].x - puntos[i].x));
  for (let i = 0; i < n; i++) {
    const [a, b] = [pendiente[i - 1] ?? pendiente[i] ?? 0, pendiente[i] ?? pendiente[i - 1] ?? 0];
    tangente.push(a * b <= 0 ? 0 : 2 * a * b / (a + b));
  }
  const muestras = [{ ...puntos[0], s: 0 }];
  for (let i = 0; i < n - 1; i++) {
    const [p, q] = [puntos[i], puntos[i + 1]], ancho = q.x - p.x;
    for (let k = 1; k <= TRAMOS; k++) {
      const t = k / TRAMOS, t2 = t * t, t3 = t2 * t, x = p.x + ancho * t;
      const y = (2 * t3 - 3 * t2 + 1) * p.y + (t3 - 2 * t2 + t) * ancho * tangente[i] + (3 * t2 - 2 * t3) * q.y + (t3 - t2) * ancho * tangente[i + 1];
      const previa = muestras.at(-1);
      muestras.push({ x, y, s: previa.s + Math.hypot(x - previa.x, y - previa.y) });
    }
  }
  return muestras;
}

/** Posición y distancia recorrida al llegar a esa altura del tiempo. */
function enX(muestras, x) {
  if (x <= muestras[0].x) return muestras[0];
  if (x >= muestras.at(-1).x) return muestras.at(-1);
  let [bajo, alto] = [0, muestras.length - 1];
  while (alto - bajo > 1) { const medio = (bajo + alto) >> 1; if (muestras[medio].x <= x) bajo = medio; else alto = medio; }
  const [p, q] = [muestras[bajo], muestras[alto]], t = (x - p.x) / (q.x - p.x);
  return { x, y: p.y + (q.y - p.y) * t, s: p.s + (q.s - p.s) * t };
}

/** Marcas redondas que cubren el rango. */
function marcas(menor, mayor) {
  const bruto = (mayor - menor) / 5 || 10, base = 10 ** Math.floor(Math.log10(bruto)), paso = [1, 2, 2.5, 5, 10].map(m => m * base).find(m => m >= bruto);
  const lista = [];
  for (let v = Math.floor(menor / paso) * paso; v < mayor + paso; v += paso) lista.push(v);
  return lista;
}

export function camino(datos) {
  const inventado = !datos.lifts.some(l => l.points.length > 1);
  if (inventado) datos = ejemplo();
  const u = UNIDADES[datos.unit], quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const lineas = datos.lifts.map(l => {
    // Dos sesiones del mismo día comparten sitio: se queda la de más peso.
    const porDia = Object.values(Object.groupBy(l.points, p => new Date(p.date).toDateString())).map(ps => ps.reduce((a, b) => b.weight >= a.weight ? { ...b, isRecord: a.isRecord || b.isRecord } : a));
    return { nombre: CORTOS[l.name] ?? l.name, puntos: porDia.map(p => ({ t: new Date(p.date).setHours(12, 0, 0, 0), kilos: p.weight, record: p.isRecord })) };
  });
  const fechas = [...new Set(lineas.flatMap(l => l.puntos.map(p => p.t)))].sort((a, b) => a - b), [inicio, fin] = [fechas[0], fechas.at(-1)];
  const subidas = lineas.map(l => `${l.nombre}: de ${numero(l.puntos[0].kilos)} a ${numero(l.puntos.at(-1).kilos)} ${u}`);

  const lienzo = svg('svg', { role: 'img', tabindex: 0, 'aria-label': `Peso máximo por sesión. ${subidas.join('. ')}. Las flechas recorren las sesiones.` });
  const repetir = h('button', { type: 'button', class: 'enlace', onclick: () => animar() }, icono('sincronizar'), 'Repetir');
  const figura = h('figure', { class: 'panel camino' },
    h('figcaption', { class: 'fila' }, h('div', { class: 'crece' }, h('h2', {}, 'Tu camino con la barra'),
      h('p', { class: 'pequeno' }, inventado ? 'Así se verá el tuyo cuando entrenes sentadilla, banca, peso muerto, press militar o remo con barra.' : `Peso máximo de cada sesión, desde el ${fechaCorta(inicio)}`)),
      inventado && h('span', { class: 'etiqueta' }, 'Datos de ejemplo'), !quieto && repetir),
    lienzo,
    !inventado && h('details', {}, h('summary', {}, 'Ver los datos'), h('table', {}, h('thead', {}, h('tr', {}, ['Levantamiento', 'Primera sesión', 'Mejor', 'Última'].map(t => h('th', { scope: 'col' }, t)))),
      h('tbody', {}, lineas.map(l => h('tr', {}, h('th', { scope: 'row' }, l.nombre), [l.puntos[0].kilos, Math.max(...l.puntos.map(p => p.kilos)), l.puntos.at(-1).kilos].map(k => h('td', {}, `${numero(k)} ${u}`))))))));

  let momento = vista || quieto ? fin : inicio, cuadro = 0, escena = null;

  function construir() {
    const ancho = lienzo.clientWidth, alto = lienzo.clientHeight;
    if (!ancho) return false;
    const kilos = lineas.flatMap(l => l.puntos.map(p => p.kilos)), mayor = Math.max(...kilos);
    // El hueco de la derecha es el del nombre más largo con su mayor peso.
    const prueba = lineas.map(l => svg('text', { class: 'nombre' }, `${l.nombre} `, svg('tspan', { class: 'kilos' }, `${numero(Math.max(...l.puntos.map(p => p.kilos)))}${l.puntos.some(p => p.kilos % 1) ? ',5' : ''} ${u}`)));
    lienzo.replaceChildren(...prueba);
    const margen = { arriba: 18, abajo: 30, izquierda: 40, derecha: Math.ceil(Math.max(...prueba.map(t => t.getComputedTextLength()))) + RADIO + 10 };
    const guias = marcas(Math.min(...kilos), mayor);
    const x = t => margen.izquierda + (t - inicio) / (fin - inicio || 1) * (ancho - margen.izquierda - margen.derecha);
    const y = k => alto - margen.abajo - (k - guias[0]) / (guias.at(-1) - guias[0]) * (alto - margen.arriba - margen.abajo);
    const hoy = svg('line', { class: 'hoy', y1: margen.arriba, y2: alto - margen.abajo }), cuando = svg('text', { y: alto - 8, 'text-anchor': 'middle' });
    const nodos = lineas.map(l => {
      const muestras = trazar(l.puntos.map(p => ({ x: x(p.t), y: y(p.kilos) }))), d = 'M' + muestras.map(m => `${m.x.toFixed(1)} ${m.y.toFixed(1)}`).join('L'), total = muestras.at(-1).s;
      const recorrido = svg('path', { class: 'recorrido', d, 'stroke-dasharray': `${total} ${total + 10}` });
      const hitos = l.puntos.map((p, i) => p.record && i > 0 && total / l.puntos.length > 14 ? svg('circle', { class: 'hito', cx: x(p.t), cy: y(p.kilos), r: 3.5 }) : null);
      const giro = svg('g', {}, svg('circle', { r: RADIO }), svg('path', { d: `M0 ${-RADIO + 4}V-6M0 ${RADIO - 4}V6` }), svg('circle', { r: 3 })); // Las dos ranuras dejan ver que rueda.
      giro.setAttribute('class', 'disco');
      const cifra = svg('tspan', { class: 'kilos' }), nombre = svg('text', { class: 'nombre' }, `${l.nombre} `, cifra);
      return { ...l, muestras, total, via: svg('path', { class: 'via', d }), recorrido, hitos, giro, cifra, nombre, vistos: -1 };
    });
    lienzo.setAttribute('viewBox', `0 0 ${ancho} ${alto}`);
    lienzo.replaceChildren(...guias.flatMap(g => [svg('line', { class: 'guia', x1: margen.izquierda - 8, x2: ancho - margen.derecha + 8, y1: y(g), y2: y(g) }), svg('text', { class: 'eje', x: 0, y: y(g) + 4 }, numero(g))]),
      hoy, cuando, ...nodos.map(n => n.via), ...nodos.map(n => n.recorrido), ...nodos.flatMap(n => n.hitos.filter(Boolean)), ...nodos.map(n => n.giro), ...nodos.map(n => n.nombre));
    const talla = alturaY => 7 + (RADIO - 7) * Math.min(1, Math.max(0, (alto - margen.abajo - alturaY) / (alto - margen.arriba - margen.abajo))); // Más peso, más disco.
    escena = { ancho, alto, margen, x, nodos, hoy, cuando, talla };
    return true;
  }

  /** Coloca todo como estaba en ese momento. El número es siempre el de la última sesión hecha, nunca uno intermedio. */
  function situar(t, celebrar = false) {
    momento = t;
    const { x, nodos, hoy, cuando, margen, ancho, alto, talla } = escena, px = x(t);
    hoy.setAttribute('x1', px); hoy.setAttribute('x2', px);
    cuando.textContent = fechaCorta(t);
    cuando.setAttribute('x', Math.min(Math.max(px, 24), ancho - 24));
    const visibles = [];
    for (const n of nodos) {
      const hechos = n.puntos.findLastIndex(p => p.t <= t), empezado = hechos >= 0;
      for (const nodo of [n.recorrido, n.giro, n.nombre]) nodo.setAttribute('visibility', empezado ? 'visible' : 'hidden');
      n.hitos.forEach((c, i) => c && (c.style.opacity = i <= hechos ? 1 : 0));
      if (celebrar && hechos > n.vistos && n.puntos[hechos].record && hechos > 0) onda(n.muestras[hechos * TRAMOS]);
      n.vistos = hechos;
      if (!empezado) continue;
      const m = enX(n.muestras, px);
      n.recorrido.setAttribute('stroke-dashoffset', n.total - m.s);
      n.giro.setAttribute('transform', `translate(${m.x} ${m.y}) rotate(${m.s / RADIO * 180 / Math.PI}) scale(${talla(m.y) / RADIO})`);
      n.cifra.textContent = `${numero(n.puntos[hechos].kilos)} ${u}`;
      visibles.push({ n, x: m.x, y: m.y });
    }
    // Los nombres se apartan entre sí, sin salirse por abajo.
    visibles.sort((a, b) => a.y - b.y);
    visibles.forEach((v, i) => { v.sitio = Math.max(v.y, i ? visibles[i - 1].sitio + ALTO_NOMBRE : margen.arriba); });
    for (let i = visibles.length - 1, tope = alto - margen.abajo - 4; i >= 0; i--, tope -= ALTO_NOMBRE) visibles[i].sitio = Math.min(visibles[i].sitio, tope);
    for (const v of visibles) { v.n.nombre.setAttribute('x', v.x + RADIO + 5); v.n.nombre.setAttribute('y', v.sitio + 4.5); }
  }

  function onda({ x, y }) {
    const nodo = svg('circle', { class: 'onda', cx: x, cy: y, r: RADIO });
    nodo.style.transformOrigin = `${x}px ${y}px`;
    lienzo.append(nodo);
    nodo.animate([{ transform: 'scale(1)', opacity: .9 }, { transform: 'scale(2.6)', opacity: 0 }], { duration: 650, easing: 'ease-out' }).finished.finally(() => nodo.remove());
  }

  function parar() { cancelAnimationFrame(cuadro); cuadro = 0; }

  function animar() {
    parar();
    vista = true;
    let empieza = null;
    escena.nodos.forEach(n => { n.vistos = -1; });
    const paso = ahora => {
      if (!lienzo.isConnected) return parar();
      empieza ??= ahora;
      const p = Math.min(1, (ahora - empieza) / DURACION), suave = p < .5 ? 2 * p * p : 1 - (2 - 2 * p) ** 2 / 2;
      situar(inicio + (fin - inicio) * suave, true);
      cuadro = p < 1 ? requestAnimationFrame(paso) : 0;
    };
    cuadro = requestAnimationFrame(paso);
  }

  const alPuntero = evento => {
    if (!escena) return;
    parar();
    const { margen, ancho } = escena, p = (evento.clientX - lienzo.getBoundingClientRect().left - margen.izquierda) / (ancho - margen.izquierda - margen.derecha);
    situar(inicio + (fin - inicio) * Math.min(1, Math.max(0, p)));
  };
  // Mover el ratón por encima no debe cortar la entrada; pulsar, sí.
  lienzo.addEventListener('pointermove', evento => { if (!cuadro) alPuntero(evento); });
  lienzo.addEventListener('pointerdown', alPuntero);
  lienzo.addEventListener('pointerleave', () => { if (!cuadro && escena) situar(fin); });
  lienzo.addEventListener('keydown', evento => {
    const destino = { ArrowLeft: () => fechas.findLast(f => f < momento) ?? inicio, ArrowRight: () => fechas.find(f => f > momento) ?? fin, Home: () => inicio, End: () => fin }[evento.key];
    if (!destino) return;
    evento.preventDefault();
    parar();
    situar(destino());
  });
  let anchoPrevio = 0;
  new ResizeObserver(() => {
    if (lienzo.clientWidth === anchoPrevio || !construir()) return;
    const primera = anchoPrevio === 0;
    anchoPrevio = lienzo.clientWidth;
    situar(momento);
    if (primera && !vista && !quieto) animar();
  }).observe(lienzo);
  return figura;
}

// Gráficos de una sola serie. Al pasar el ratón, tocar o llegar con el teclado se ve el valor exacto; los datos están también en una tabla.
import { h, svg, numero, fechaCorta } from './base.js';

function globo(figura) {
  const nodo = h('div', { class: 'globo', hidden: true });
  figura.append(nodo);
  return {
    mostrar(texto, x) { nodo.textContent = texto; nodo.hidden = false; nodo.style.left = Math.min(Math.max(x, nodo.offsetWidth / 2), figura.clientWidth - nodo.offsetWidth / 2) + 'px'; },
    ocultar() { nodo.hidden = true; }
  };
}

/** Una columna por periodo. Solo llevan rótulo la mayor y la última. */
export function columnas(titulo, datos, unidad) {
  const maximo = Math.max(...datos.map(d => d.valor)), mayor = datos.findIndex(d => d.valor === maximo);
  const figura = h('figure', { class: 'grafico' }, h('figcaption', {}, titulo));
  const zona = h('div', { class: 'columnas' });
  figura.append(zona, h('div', { class: 'ejes', 'aria-hidden': 'true' }, datos.map((d, i) => h('span', {}, (datos.length - 1 - i) % 2 === 0 ? d.etiqueta : ''))),
    h('details', {}, h('summary', {}, 'Ver los datos'), h('table', {}, h('tbody', {}, datos.map(d => h('tr', {}, h('th', { scope: 'row' }, d.etiqueta), h('td', {}, `${numero(d.valor)} ${unidad}`)))))));
  const ayuda = globo(figura);
  datos.forEach((d, i) => {
    const barra = h('div', { class: 'barrita' });
    barra.style.height = maximo > 0 ? `${d.valor / maximo * 82}%` : '0';
    const texto = `${d.etiqueta}: ${numero(d.valor)} ${unidad}`;
    const ver = evento => ayuda.mostrar(texto, evento.currentTarget.offsetLeft + evento.currentTarget.offsetWidth / 2);
    zona.append(h('div', { tabindex: 0, role: 'img', 'aria-label': texto, onpointerenter: ver, onfocus: ver, onpointerleave: ayuda.ocultar, onblur: ayuda.ocultar },
      d.valor > 0 && (i === mayor || i === datos.length - 1) && h('span', { class: 'rotulo' }, numero(d.valor, 0)), barra));
  });
  return figura;
}

/** Barras horizontales ordenadas, cada una con su valor. */
export function filas(titulo, datos, unidad) {
  const maximo = Math.max(...datos.map(d => d.valor));
  return h('figure', { class: 'grafico' }, h('figcaption', {}, titulo), h('div', { class: 'filas' }, datos.map(d => {
    const barra = h('div', { class: 'barrita' });
    barra.style.width = `${d.valor / maximo * 100}%`;
    return [h('span', {}, d.etiqueta), h('div', {}, barra), h('span', {}, `${numero(d.valor, 0)} ${unidad}`)];
  })));
}

/** Evolución en el tiempo. `puntos`: { fecha, valor }, del más antiguo al más reciente. */
export function linea(titulo, puntos, formato) {
  const figura = h('figure', { class: 'grafico linea' }, h('figcaption', {}, titulo));
  const lienzo = svg('svg', { role: 'img', tabindex: 0, 'aria-label': `${titulo}. De ${formato(puntos[0].valor)} a ${formato(puntos.at(-1).valor)} en ${puntos.length} sesiones. Las flechas recorren los valores.` });
  figura.append(lienzo);
  const ayuda = globo(figura);
  const alto = 224, margen = { arriba: 28, abajo: 26, izquierda: 64, derecha: 10 };
  let elegido = puntos.length - 1, posiciones = [], cruz;

  function dibujar() {
    const ancho = figura.clientWidth;
    if (!ancho) return;
    const valores = puntos.map(p => p.valor), [menor, mayor] = [Math.min(...valores), Math.max(...valores)];
    // Una línea compara posiciones, no longitudes: el eje puede no empezar en cero, y por eso se rotulan sus extremos.
    const holgura = (mayor - menor || mayor || 1) * 0.15, [abajo, arriba] = [Math.max(0, menor - holgura), mayor + holgura];
    const [t0, t1] = [puntos[0].fecha, puntos.at(-1).fecha].map(f => new Date(f).getTime());
    const x = f => t1 === t0 ? ancho / 2 : margen.izquierda + (new Date(f).getTime() - t0) / (t1 - t0) * (ancho - margen.izquierda - margen.derecha);
    const y = v => alto - margen.abajo - (v - abajo) / (arriba - abajo) * (alto - margen.arriba - margen.abajo);
    posiciones = puntos.map(p => [x(p.fecha), y(p.valor)]);
    const guia = v => [svg('line', { class: 'guia', x1: margen.izquierda - 10, x2: ancho, y1: y(v), y2: y(v) }), svg('text', { x: 0, y: y(v) + 4 }, formato(v))];
    cruz = svg('line', { class: 'cruz', y1: margen.arriba, y2: alto - margen.abajo, visibility: 'hidden' });
    lienzo.setAttribute('viewBox', `0 0 ${ancho} ${alto}`);
    lienzo.replaceChildren(...(mayor > menor ? [...guia(mayor), ...guia(menor)] : guia(mayor)), cruz,
      svg('path', { class: 'trazo', d: posiciones.map(([a, b], i) => `${i ? 'L' : 'M'}${a} ${b}`).join('') }),
      ...posiciones.filter((_, i) => puntos.length <= 40 || i === puntos.length - 1).map(([cx, cy]) => svg('circle', { cx, cy, r: 5 })),
      svg('text', { x: margen.izquierda - 10, y: alto - 6 }, fechaCorta(puntos[0].fecha)), ...(t1 > t0 ? [svg('text', { x: ancho, y: alto - 6, 'text-anchor': 'end' }, fechaCorta(puntos.at(-1).fecha))] : []));
  }

  function ver(i) {
    elegido = i;
    const px = posiciones[i][0];
    cruz.setAttribute('x1', px); cruz.setAttribute('x2', px); cruz.setAttribute('visibility', 'visible');
    ayuda.mostrar(`${fechaCorta(puntos[i].fecha)}: ${formato(puntos[i].valor)}`, px);
  }
  const ocultar = () => { cruz?.setAttribute('visibility', 'hidden'); ayuda.ocultar(); };
  const cercano = evento => {
    const px = evento.clientX - lienzo.getBoundingClientRect().left;
    ver(posiciones.reduce((mejor, [x], i) => Math.abs(x - px) < Math.abs(posiciones[mejor][0] - px) ? i : mejor, 0));
  };
  lienzo.addEventListener('pointermove', cercano);
  lienzo.addEventListener('pointerdown', cercano);
  lienzo.addEventListener('pointerleave', ocultar);
  lienzo.addEventListener('focus', () => ver(elegido));
  lienzo.addEventListener('blur', ocultar);
  lienzo.addEventListener('keydown', evento => {
    const paso = { ArrowLeft: -1, ArrowRight: 1 }[evento.key];
    if (paso) { evento.preventDefault(); ver(Math.min(Math.max(elegido + paso, 0), puntos.length - 1)); }
  });
  new ResizeObserver(dibujar).observe(figura);
  return figura;
}

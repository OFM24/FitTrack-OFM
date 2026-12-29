// El camino de los básicos: cada levantamiento es un disco que rueda por la línea de sus pesos, desde la primera sesión hasta hoy.
// Al terminar queda como gráfico, y se recorre con el ratón, el dedo o las flechas.
import { Boton, Etiqueta, Icono, fechaCorta, numero } from '@ofm24/ui';
import { useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react';
import type { LiftPaths } from '../api.gen';
import { UNIDADES } from '../textos';
import { TRAMOS, ejemplo, enX, marcas, preparar, repartir, trazar } from './trazado';

const DURACION = 6000, RADIO = 14, ALTO_NOMBRE = 19, ARRIBA = 18, ABAJO = 30, IZQUIERDA = 40;
let vista = false; // Se anima al abrir la aplicación; al volver al inicio, no.

/** Recorre de 0 a 1 con salida y llegada suaves. Devuelve cómo pararlo. */
function reproducir(duracion: number, alAvanzar: (parte: number) => void, alAcabar: () => void) {
  let empieza: number | null = null, cuadro = requestAnimationFrame(function paso(ahora) {
    const p = Math.min(1, (ahora - (empieza ??= ahora)) / duracion);
    alAvanzar(p < .5 ? 2 * p * p : 1 - (2 - 2 * p) ** 2 / 2);
    if (p < 1) cuadro = requestAnimationFrame(paso); else alAcabar();
  });
  return () => cancelAnimationFrame(cuadro);
}

/** Las partes de un levantamiento que se mueven. React las crea y la animación las coloca, sin volver a dibujar en cada fotograma. */
interface Partes { recorrido?: SVGPathElement | null; disco?: SVGGElement | null; nombre?: SVGTextElement | null; cifra?: SVGTSpanElement | null; hitos: (SVGCircleElement | null)[]; vistos: number }

export function Camino({ datos: propios }: { datos: LiftPaths }) {
  const inventado = !propios.lifts.some(l => l.points.length > 1);
  const datos = useMemo(() => inventado ? ejemplo() : propios, [inventado, propios]), u = UNIDADES[datos.unit];
  const lineas = useMemo(() => preparar(datos), [datos]);
  const fechas = useMemo(() => [...new Set(lineas.flatMap(l => l.puntos.map(p => p.t)))].sort((a, b) => a - b), [lineas]);
  const inicio = fechas[0]!, fin = fechas.at(-1)!, quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;

  const lienzo = useRef<SVGSVGElement>(null), hoy = useRef<SVGLineElement>(null), cuando = useRef<SVGTextElement>(null), ondas = useRef<SVGGElement>(null), medidor = useRef<SVGGElement>(null);
  const partes = useRef<Partes[]>([]), momento = useRef(vista || quieto ? fin : inicio), marcha = useRef<(() => void) | null>(null);
  const [{ ancho, alto, derecha }, setMedidas] = useState({ ancho: 0, alto: 0, derecha: 0 });

  useLayoutEffect(() => {
    const nodo = lienzo.current!;
    // El hueco de la derecha es el del nombre más largo con su mayor peso.
    const medir = () => setMedidas({ ancho: nodo.clientWidth, alto: nodo.clientHeight, derecha: Math.ceil(Math.max(...[...medidor.current!.children].map(t => (t as SVGTextElement).getComputedTextLength?.() ?? 0))) + RADIO + 10 });
    const vigia = new ResizeObserver(medir);
    vigia.observe(nodo);
    medir();
    void document.fonts?.ready.then(() => { if (nodo.isConnected) medir(); });
    return () => vigia.disconnect();
  }, [lineas]);

  const escena = useMemo(() => {
    if (!ancho) return null;
    const kilos = lineas.flatMap(l => l.puntos.map(p => p.kilos)), guias = marcas(Math.min(...kilos), Math.max(...kilos)), menor = guias[0]!, mayor = guias.at(-1)!;
    const x = (t: number) => IZQUIERDA + (t - inicio) / (fin - inicio || 1) * (ancho - IZQUIERDA - derecha);
    const y = (k: number) => alto - ABAJO - (k - menor) / (mayor - menor) * (alto - ARRIBA - ABAJO);
    return {
      x, y, guias, lineas: lineas.map(l => {
        const muestras = trazar(l.puntos.map(p => ({ x: x(p.t), y: y(p.kilos) }))), total = muestras.at(-1)!.s;
        return { ...l, muestras, total, d: 'M' + muestras.map(m => `${m.x.toFixed(1)} ${m.y.toFixed(1)}`).join('L'), conHitos: total / l.puntos.length > 14 };
      })
    };
  }, [ancho, alto, derecha, lineas, inicio, fin]);

  /** Coloca todo como estaba en ese momento. El número es siempre el de la última sesión hecha, nunca uno intermedio. */
  function situar(t: number, celebrar = false) {
    momento.current = t;
    if (!escena || !hoy.current) return;
    const px = escena.x(t);
    hoy.current!.setAttribute('x1', String(px));
    hoy.current!.setAttribute('x2', String(px));
    cuando.current!.textContent = fechaCorta(t);
    cuando.current!.setAttribute('x', String(Math.min(Math.max(px, 24), ancho - 24)));
    const visibles: { p: Partes; x: number; y: number }[] = [];
    escena.lineas.forEach((l, i) => {
      const p = partes.current[i]!, hechos = l.puntos.findLastIndex(h => h.t <= t), m = enX(l.muestras, px);
      for (const nodo of [p.recorrido, p.disco, p.nombre]) nodo!.setAttribute('visibility', hechos < 0 ? 'hidden' : 'visible');
      p.hitos.forEach((c, k) => { if (c) c.style.opacity = k <= hechos ? '1' : '0'; });
      if (celebrar && hechos > Math.max(p.vistos, 0) && l.puntos[hechos]!.record) onda(l.muestras[hechos * TRAMOS]!);
      p.vistos = hechos;
      if (hechos < 0) return;
      // Más peso, más disco. Y rueda: gira lo que ha recorrido.
      const talla = (7 + (RADIO - 7) * Math.min(1, Math.max(0, (alto - ABAJO - m.y) / (alto - ARRIBA - ABAJO)))) / RADIO;
      p.recorrido!.setAttribute('stroke-dashoffset', String(l.total - m.s));
      p.disco!.setAttribute('transform', `translate(${m.x} ${m.y}) rotate(${m.s / RADIO * 180 / Math.PI}) scale(${talla})`);
      p.cifra!.textContent = `${numero(l.puntos[hechos]!.kilos)} ${u}`;
      visibles.push({ p, x: m.x, y: m.y });
    });
    repartir(visibles.map(v => v.y), ALTO_NOMBRE, ARRIBA, alto - ABAJO - 4).forEach((sitio, i) => {
      const { p, x } = visibles[i]!;
      p.nombre!.setAttribute('x', String(x + RADIO + 5));
      p.nombre!.setAttribute('y', String(sitio + 4.5));
    });
  }

  function onda({ x, y }: { x: number; y: number }) {
    const nodo = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
    for (const [k, v] of Object.entries({ class: 'onda', cx: x, cy: y, r: RADIO })) nodo.setAttribute(k, String(v));
    nodo.style.transformOrigin = `${x}px ${y}px`;
    ondas.current!.append(nodo);
    void nodo.animate([{ transform: 'scale(1)', opacity: .9 }, { transform: 'scale(2.6)', opacity: 0 }], { duration: 650, easing: 'ease-out' }).finished.catch(() => {}).then(() => nodo.remove());
  }

  const parar = () => { marcha.current?.(); marcha.current = null; };
  function animar() {
    parar();
    vista = true;
    partes.current.forEach(p => { p.vistos = -1; });
    // Siempre la última versión de «situar»: si la ventana cambia de tamaño a mitad, sigue en su sitio.
    marcha.current = reproducir(DURACION, p => ultima.current(inicio + (fin - inicio) * p, true), () => { marcha.current = null; });
  }
  const ultima = useRef(situar);
  useLayoutEffect(() => { ultima.current = situar; situar(momento.current); });
  const lista = escena !== null;
  useLayoutEffect(() => {
    if (lista && !vista && !quieto) animar();
    return parar; // En este efecto y no en uno diferido: tiene que parar antes de que desaparezca el dibujo.
    // Solo al aparecer: después manda quien mira.
  }, [lista]);

  const alPuntero = ({ clientX }: PointerEvent) => {
    parar();
    const p = (clientX - lienzo.current!.getBoundingClientRect().left - IZQUIERDA) / (ancho - IZQUIERDA - derecha);
    situar(inicio + (fin - inicio) * Math.min(1, Math.max(0, p)));
  };
  const alTeclear = (evento: KeyboardEvent) => {
    const t = momento.current, destino = { ArrowLeft: fechas.findLast(f => f < t) ?? inicio, ArrowRight: fechas.find(f => f > t) ?? fin, Home: inicio, End: fin }[evento.key];
    if (destino === undefined) return;
    evento.preventDefault();
    parar();
    situar(destino);
  };

  const mejor = (l: { puntos: { kilos: number }[] }) => Math.max(...l.puntos.map(p => p.kilos));
  return <figure className="panel camino">
    <figcaption className="fila">
      <div className="crece"><h2>Tu camino con la barra</h2>
        <p className="pequeno">{inventado ? 'Así se verá el tuyo cuando entrenes sentadilla, banca, peso muerto, press militar o remo con barra.' : `Peso máximo de cada sesión, desde el ${fechaCorta(inicio)}`}</p></div>
      {inventado && <Etiqueta>Datos de ejemplo</Etiqueta>}
      {!quieto && <Boton variante="enlace" onClick={animar}><Icono nombre="sincronizar" />Repetir</Boton>}
    </figcaption>
    {/* Mover el ratón por encima no corta la entrada; pulsar, sí. */}
    <svg ref={lienzo} className="lienzo" role="img" tabIndex={0} viewBox={`0 0 ${ancho || 1} ${alto || 1}`} onPointerMove={e => { if (!marcha.current) alPuntero(e); }} onPointerDown={alPuntero} onPointerLeave={() => { if (!marcha.current) situar(fin); }} onKeyDown={alTeclear}
      aria-label={`Peso máximo por sesión. ${lineas.map(l => `${l.nombre}: de ${numero(l.puntos[0]!.kilos)} a ${numero(l.puntos.at(-1)!.kilos)} ${u}`).join('. ')}. Las flechas recorren las sesiones.`}>
      <g ref={medidor} visibility="hidden" aria-hidden="true">{lineas.map(l => <text key={l.nombre} className="nombre">{l.nombre} <tspan className="kilos">{numero(mejor(l))}{l.puntos.some(p => p.kilos % 1) && mejor(l) % 1 === 0 && ',5'} {u}</tspan></text>)}</g>
      {escena && <>
        {escena.guias.map(g => <g key={g}><line className="guia" x1={IZQUIERDA - 8} x2={ancho - derecha + 8} y1={escena.y(g)} y2={escena.y(g)} /><text className="eje" x={0} y={escena.y(g) + 4}>{numero(g)}</text></g>)}
        <line ref={hoy} className="hoy" y1={ARRIBA} y2={alto - ABAJO} /><text ref={cuando} y={alto - 8} textAnchor="middle" />
        {escena.lineas.map(l => <path key={l.nombre} className="via" d={l.d} />)}
        {escena.lineas.map((l, i) => {
          const p = partes.current[i] ??= { hitos: [], vistos: -1 };
          return <g key={l.nombre}><path ref={n => { p.recorrido = n; }} className="recorrido" d={l.d} strokeDasharray={`${l.total} ${l.total + 10}`} />
            {l.puntos.map((h, k) => l.conHitos && h.record && k > 0 && <circle key={h.t} ref={n => { p.hitos[k] = n; }} className="hito" cx={escena.x(h.t)} cy={escena.y(h.kilos)} r={3.5} />)}</g>;
        })}
        <g ref={ondas} />
        {escena.lineas.map((l, i) => <g key={l.nombre} ref={n => { partes.current[i]!.disco = n; }} className="disco"><circle r={RADIO} /><path d={`M0 ${4 - RADIO}V-6M0 ${RADIO - 4}V6`} /><circle r={3} /></g>)}
        {escena.lineas.map((l, i) => <text key={l.nombre} ref={n => { partes.current[i]!.nombre = n; }} className="nombre">{l.nombre} <tspan ref={n => { partes.current[i]!.cifra = n; }} className="kilos" /></text>)}
      </>}
    </svg>
    {!inventado && <details><summary>Ver los datos</summary><table><thead><tr>{['Levantamiento', 'Primera sesión', 'Mejor', 'Última'].map(t => <th key={t} scope="col">{t}</th>)}</tr></thead>
      <tbody>{lineas.map(l => <tr key={l.nombre}><th scope="row">{l.nombre}</th>{[l.puntos[0]!.kilos, mejor(l), l.puntos.at(-1)!.kilos].map((k, i) => <td key={i}>{numero(k)} {u}</td>)}</tr>)}</tbody></table></details>}
  </figure>;
}

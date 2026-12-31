// Lo que se mueve del camino. React crea las piezas y aquí se colocan, sin volver a dibujar en cada fotograma.
import { fechaCorta, numero } from '@ofm24/ui';
import { ABAJO, ARRIBA, RADIO, type Escena } from './escena';
import { TRAMOS, enX, repartir, type Muestra } from './trazado';

const ALTO_NOMBRE = 19;

/** Las piezas de un levantamiento. */
export interface Piezas {
  recorrido?: SVGPathElement | null;
  disco?: SVGGElement | null;
  nombre?: SVGTextElement | null;
  cifra?: SVGTSpanElement | null;
  hitos: (SVGCircleElement | null)[];
  /** La última sesión enseñada, para celebrar cada récord una vez. */
  vistos: number;
}

export interface Dibujo {
  hoy: SVGLineElement | null;
  cuando: SVGTextElement | null;
  ondas: SVGGElement | null;
  piezas: Piezas[];
}

/** Recorre de 0 a 1 con salida y llegada suaves. Devuelve cómo pararlo. */
export function reproducir(duracion: number, alAvanzar: (parte: number) => void, alAcabar: () => void) {
  let empieza: number | null = null;
  let cuadro = requestAnimationFrame(function paso(ahora) {
    const p = Math.min(1, (ahora - (empieza ??= ahora)) / duracion);
    alAvanzar(p < 0.5 ? 2 * p * p : 1 - (2 - 2 * p) ** 2 / 2);
    if (p < 1) cuadro = requestAnimationFrame(paso);
    else alAcabar();
  });
  return () => cancelAnimationFrame(cuadro);
}

/** Coloca todo como estaba en ese momento. El número es siempre el de la última sesión hecha, nunca uno intermedio. */
export function colocar(dibujo: Dibujo, escena: Escena, t: number, unidad: string, celebrar: boolean) {
  const { ancho, alto } = escena;
  const px = escena.x(t);
  dibujo.hoy!.setAttribute('x1', String(px));
  dibujo.hoy!.setAttribute('x2', String(px));
  dibujo.cuando!.textContent = fechaCorta(t);
  dibujo.cuando!.setAttribute('x', String(Math.min(Math.max(px, 24), ancho - 24)));

  const visibles: { piezas: Piezas; x: number; y: number }[] = [];
  escena.vias.forEach((via, i) => {
    const piezas = dibujo.piezas[i]!;
    const hechos = via.puntos.findLastIndex(h => h.t <= t);
    for (const nodo of [piezas.recorrido, piezas.disco, piezas.nombre]) nodo!.setAttribute('visibility', hechos < 0 ? 'hidden' : 'visible');
    piezas.hitos.forEach((hito, k) => {
      if (hito) hito.style.opacity = k <= hechos ? '1' : '0';
    });
    if (celebrar && hechos > Math.max(piezas.vistos, 0) && via.puntos[hechos]!.record) onda(dibujo.ondas!, via.muestras[hechos * TRAMOS]!);
    piezas.vistos = hechos;
    if (hechos < 0) return;

    const m = enX(via.muestras, px);
    piezas.recorrido!.setAttribute('stroke-dashoffset', String(via.total - m.s));
    piezas.disco!.setAttribute('transform', rodar(m, alto));
    piezas.cifra!.textContent = `${numero(via.puntos[hechos]!.kilos)} ${unidad}`;
    visibles.push({ piezas, x: m.x, y: m.y });
  });

  const alturas = visibles.map(v => v.y);
  repartir(alturas, ALTO_NOMBRE, ARRIBA, alto - ABAJO - 4).forEach((sitio, i) => {
    const { piezas, x } = visibles[i]!;
    piezas.nombre!.setAttribute('x', String(x + RADIO + 5));
    piezas.nombre!.setAttribute('y', String(sitio + 4.5));
  });
}

/** Más peso, más disco. Y rueda: gira lo que ha recorrido. */
function rodar(m: Muestra, alto: number) {
  const altura = Math.min(1, Math.max(0, (alto - ABAJO - m.y) / (alto - ARRIBA - ABAJO)));
  const talla = (7 + (RADIO - 7) * altura) / RADIO;
  const giro = ((m.s / RADIO) * 180) / Math.PI;
  return `translate(${m.x} ${m.y}) rotate(${giro}) scale(${talla})`;
}

function onda(ondas: SVGGElement, { x, y }: Muestra) {
  const nodo = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
  for (const [k, v] of Object.entries({ class: 'onda', cx: x, cy: y, r: RADIO })) nodo.setAttribute(k, String(v));
  nodo.style.transformOrigin = `${x}px ${y}px`;
  ondas.append(nodo);
  const crecer = [
    { transform: 'scale(1)', opacity: 0.9 },
    { transform: 'scale(2.6)', opacity: 0 }
  ];
  const { finished } = nodo.animate(crecer, { duration: 650, easing: 'ease-out' });
  void finished.catch(() => {}).then(() => nodo.remove());
}

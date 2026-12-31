// Los cálculos del camino de los básicos, sin nada de pantalla.
import type { LiftPaths } from '../api.gen';

const CORTOS: Record<string, string> = {
  'Sentadilla trasera con barra': 'Sentadilla',
  'Press de banca con barra': 'Banca',
  'Peso muerto convencional': 'Peso muerto',
  'Press militar con barra': 'Militar',
  'Remo con barra': 'Remo'
};
export const TRAMOS = 12;

export interface Hito {
  t: number;
  kilos: number;
  record: boolean;
}
export interface Levantamiento {
  nombre: string;
  puntos: Hito[];
}
export interface Muestra {
  x: number;
  y: number;
  /** Distancia recorrida hasta aquí. */ s: number;
}

/** Dos sesiones del mismo día comparten sitio: se queda la de más peso. */
export function preparar(datos: LiftPaths): Levantamiento[] {
  return datos.lifts.map(({ name, points }) => {
    const dias = new Map<number, Hito>();
    for (const p of points) {
      const t = new Date(p.date).setHours(12, 0, 0, 0);
      const previo = dias.get(t);
      dias.set(t, { t, kilos: Math.max(previo?.kilos ?? 0, p.weight), record: p.isRecord || (previo?.record ?? false) });
    }
    return { nombre: CORTOS[name] ?? name, puntos: [...dias.values()] };
  });
}

/** Progreso inventado, para enseñar la animación a quien aún no tiene historial. Se rotula siempre como ejemplo. */
export function ejemplo(ahora = Date.now()): LiftPaths {
  const dia = 864e5;
  const lifts = (
    [
      ['Sentadilla trasera con barra', 60, 2.5],
      ['Press de banca con barra', 45, 1.4],
      ['Peso muerto convencional', 80, 3.2],
      ['Press militar con barra', 30, 0.8]
    ] as const
  ).map(([name, inicio, paso], j) => {
    let mejor = 0;
    return {
      exerciseId: name,
      name,
      points: Array.from({ length: 14 }, (_, i) => {
        const weight = Math.round((inicio + paso * i - (i % 5 === 4 ? paso * 2.5 : 0)) / 2.5) * 2.5;
        const isRecord = weight > mejor;
        mejor = Math.max(mejor, weight);
        return { date: new Date(ahora - (13 - i) * 8 * dia - j * dia).toISOString(), weight, isRecord };
      })
    };
  });
  return { unit: 'Kg', lifts };
}

/** Curva que pasa por todos los puntos sin inventar subidas ni bajadas entre ellos (Fritsch-Carlson). */
export function trazar(puntos: readonly { x: number; y: number }[]): Muestra[] {
  const pendiente = puntos.slice(1).map((q, i) => (q.y - puntos[i]!.y) / (q.x - puntos[i]!.x));
  const tangente = puntos.map((_, i) => {
    const a = pendiente[i - 1] ?? pendiente[i] ?? 0;
    const b = pendiente[i] ?? a;
    return a * b <= 0 ? 0 : (2 * a * b) / (a + b);
  });
  const muestras: Muestra[] = [{ ...puntos[0]!, s: 0 }];
  puntos.slice(1).forEach((q, i) => {
    const p = puntos[i]!;
    const ancho = q.x - p.x;
    for (let k = 1; k <= TRAMOS; k++) {
      const t = k / TRAMOS;
      const t2 = t * t;
      const t3 = t2 * t;
      const x = p.x + ancho * t;
      const previa = muestras.at(-1)!;
      const y =
        (2 * t3 - 3 * t2 + 1) * p.y +
        (t3 - 2 * t2 + t) * ancho * tangente[i]! +
        (3 * t2 - 2 * t3) * q.y +
        (t3 - t2) * ancho * tangente[i + 1]!;
      muestras.push({ x, y, s: previa.s + Math.hypot(x - previa.x, y - previa.y) });
    }
  });
  return muestras;
}

/** Posición y distancia recorrida al llegar a esa altura del tiempo. */
export function enX(muestras: readonly Muestra[], x: number): Muestra {
  const primera = muestras[0]!;
  const ultima = muestras.at(-1)!;
  if (x <= primera.x) return primera;
  if (x >= ultima.x) return ultima;
  let bajo = 0;
  let alto = muestras.length - 1;
  while (alto - bajo > 1) {
    const medio = (bajo + alto) >> 1;
    if (muestras[medio]!.x <= x) bajo = medio;
    else alto = medio;
  }
  const p = muestras[bajo]!;
  const q = muestras[alto]!;
  const t = (x - p.x) / (q.x - p.x);
  return { x, y: p.y + (q.y - p.y) * t, s: p.s + (q.s - p.s) * t };
}

/** Marcas redondas que cubren el rango. Al menos dos: con un solo peso también hace falta escala. */
export function marcas(menor: number, mayor: number) {
  const bruto = (mayor - menor) / 5 || 10;
  const base = 10 ** Math.floor(Math.log10(bruto));
  const paso = [1, 2, 2.5, 5, 10].map(m => m * base).find(m => m >= bruto) ?? bruto;
  const lista: number[] = [];
  for (let v = Math.floor(menor / paso) * paso; v < mayor + paso || lista.length < 2; v += paso) lista.push(v);
  return lista;
}

/** Aparta los nombres entre sí, de arriba abajo, sin pasar del límite inferior. */
export function repartir(alturas: readonly number[], hueco: number, arriba: number, abajo: number) {
  const orden = alturas.map((y, i) => ({ y, i })).sort((a, b) => a.y - b.y);
  const sitios = alturas.map(() => 0);
  let previo = arriba - hueco;
  for (const { y, i } of orden) sitios[i] = previo = Math.max(y, previo + hueco);
  let tope = abajo;
  for (const { i } of orden.toReversed()) {
    sitios[i] = Math.min(sitios[i]!, tope);
    tope -= hueco;
  }
  return sitios;
}

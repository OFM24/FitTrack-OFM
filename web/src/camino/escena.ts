// El camino llevado al tamaño del lienzo: dónde cae cada fecha, cada peso y cada curva.
import { marcas, trazar, type Levantamiento, type Muestra } from './trazado';

export const RADIO = 14;
export const ARRIBA = 18;
export const ABAJO = 30;
export const IZQUIERDA = 40;

export interface Medidas {
  ancho: number;
  alto: number;
  /** Hueco para los nombres. */
  derecha: number;
}

/** La curva de un levantamiento. */
export interface Via extends Levantamiento {
  muestras: Muestra[];
  total: number;
  d: string;
  conHitos: boolean;
}

export interface Escena extends Medidas {
  x: (t: number) => number;
  y: (kilos: number) => number;
  guias: number[];
  vias: Via[];
}

/** Null mientras no se sabe el tamaño. */
export function componer(lineas: readonly Levantamiento[], inicio: number, fin: number, medidas: Medidas): Escena | null {
  const { ancho, alto, derecha } = medidas;
  if (!ancho) return null;
  const kilos = lineas.flatMap(l => l.puntos.map(p => p.kilos));
  const guias = marcas(Math.min(...kilos), Math.max(...kilos));
  const menor = guias[0]!;
  const mayor = guias.at(-1)!;
  const x = (t: number) => IZQUIERDA + ((t - inicio) / (fin - inicio || 1)) * (ancho - IZQUIERDA - derecha);
  const y = (k: number) => alto - ABAJO - ((k - menor) / (mayor - menor)) * (alto - ARRIBA - ABAJO);
  const vias = lineas.map(l => {
    const muestras = trazar(l.puntos.map(p => ({ x: x(p.t), y: y(p.kilos) })));
    const total = muestras.at(-1)!.s;
    const d = 'M' + muestras.map(m => `${m.x.toFixed(1)} ${m.y.toFixed(1)}`).join('L');
    return { ...l, muestras, total, d, conHitos: total / l.puntos.length > 14 };
  });
  return { ...medidas, x, y, guias, vias };
}

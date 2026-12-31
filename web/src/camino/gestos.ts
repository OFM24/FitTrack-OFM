import type { KeyboardEvent, PointerEvent } from 'react';
import { IZQUIERDA, type Medidas } from './escena';
import type { Recorrido } from './useRecorrido';

/** Recorrer el camino con el ratón, el dedo o las flechas. Mover el ratón por encima no corta la entrada; pulsar, sí. */
export function gestos(recorrido: Recorrido, fechas: readonly number[], { ancho, derecha }: Medidas) {
  const inicio = fechas[0]!;
  const fin = fechas.at(-1)!;

  const alPuntero = ({ clientX, currentTarget }: PointerEvent) => {
    const parte = (clientX - currentTarget.getBoundingClientRect().left - IZQUIERDA) / (ancho - IZQUIERDA - derecha);
    recorrido.irA(inicio + (fin - inicio) * Math.min(1, Math.max(0, parte)));
  };
  const alTeclear = (evento: KeyboardEvent) => {
    const t = recorrido.momento.current;
    const destinos: Record<string, number> = {
      ArrowLeft: fechas.findLast(f => f < t) ?? inicio,
      ArrowRight: fechas.find(f => f > t) ?? fin,
      Home: inicio,
      End: fin
    };
    const destino = destinos[evento.key];
    if (destino === undefined) return;
    evento.preventDefault();
    recorrido.irA(destino);
  };

  return {
    onPointerDown: alPuntero,
    onPointerMove: (evento: PointerEvent) => {
      if (!recorrido.enMarcha()) alPuntero(evento);
    },
    onPointerLeave: () => {
      if (!recorrido.enMarcha()) recorrido.irA(fin);
    },
    onKeyDown: alTeclear
  };
}

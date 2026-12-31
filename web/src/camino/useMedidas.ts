import { useLayoutEffect, useRef, useState } from 'react';
import { RADIO, type Medidas } from './escena';
import type { Levantamiento } from './trazado';

const largo = (nodo: Element) => (nodo as SVGTextElement).getComputedTextLength?.() ?? 0;

/** El tamaño del lienzo, también cuando cambia. El hueco de la derecha es el del nombre más largo con su mayor peso. */
export function useMedidas(lineas: readonly Levantamiento[]) {
  const lienzo = useRef<SVGSVGElement>(null);
  const medidor = useRef<SVGGElement>(null);
  const [medidas, setMedidas] = useState<Medidas>({ ancho: 0, alto: 0, derecha: 0 });

  useLayoutEffect(() => {
    const nodo = lienzo.current!;
    const medir = () => {
      const nombre = Math.max(...[...medidor.current!.children].map(largo));
      setMedidas({ ancho: nodo.clientWidth, alto: nodo.clientHeight, derecha: Math.ceil(nombre) + RADIO + 10 });
    };
    const vigia = new ResizeObserver(medir);
    vigia.observe(nodo);
    medir();
    void document.fonts?.ready.then(() => {
      if (nodo.isConnected) medir();
    });
    return () => vigia.disconnect();
  }, [lineas]);

  return { lienzo, medidor, medidas };
}

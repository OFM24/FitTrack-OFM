import { useLayoutEffect, useRef } from 'react';
import type { Escena } from './escena';
import { colocar, reproducir, type Dibujo } from './movimiento';

const DURACION = 6000;
let vista = false; // Se anima al abrir la aplicación; al volver al inicio, no.

/** En qué momento está el camino: lo lleva la animación hasta que alguien elige otro. */
export function useRecorrido(escena: Escena | null, inicio: number, fin: number, unidad: string) {
  const quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const dibujo = useRef<Dibujo>({ hoy: null, cuando: null, ondas: null, piezas: [] }).current;
  const momento = useRef(vista || quieto ? fin : inicio);
  const marcha = useRef<(() => void) | null>(null);

  function situar(t: number, celebrar = false) {
    momento.current = t;
    if (escena && dibujo.hoy) colocar(dibujo, escena, t, unidad, celebrar);
  }

  function parar() {
    marcha.current?.();
    marcha.current = null;
  }

  function animar() {
    parar();
    vista = true;
    for (const piezas of dibujo.piezas) piezas.vistos = -1;
    // Siempre la última versión de «situar»: si la ventana cambia de tamaño a mitad, sigue en su sitio.
    const avanzar = (parte: number) => ultima.current(inicio + (fin - inicio) * parte, true);
    marcha.current = reproducir(DURACION, avanzar, () => {
      marcha.current = null;
    });
  }

  const ultima = useRef(situar);
  useLayoutEffect(() => {
    ultima.current = situar;
    situar(momento.current);
  });
  const lista = escena !== null;
  useLayoutEffect(() => {
    if (lista && !vista && !quieto) animar();
    return parar; // En este efecto y no en uno diferido: tiene que parar antes de que desaparezca el dibujo.
    // Solo al aparecer: después manda quien mira.
  }, [lista]);

  return {
    dibujo,
    quieto,
    momento,
    animar,
    enMarcha: () => marcha.current !== null,
    /** Quien mira elige el momento: la animación se para. */
    irA: (t: number) => {
      parar();
      situar(t);
    }
  };
}

export type Recorrido = ReturnType<typeof useRecorrido>;

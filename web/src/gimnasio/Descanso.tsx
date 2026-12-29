// Cuenta atrás entre series. Usa la hora de fin, no los tics: sigue bien aunque el móvil duerma la página.
import { Boton } from '@ofm24/ui';
import { useEffect, useState, useSyncExternalStore } from 'react';
import { tiempo } from '../textos';

let fin = 0;
const oyentes = new Set<() => void>();
const poner = (cuando: number) => { fin = cuando; oyentes.forEach(o => o()); };
const suscribir = (oyente: () => void) => { oyentes.add(oyente); return () => { oyentes.delete(oyente); }; };

export const pararDescanso = () => poner(0);
export const empezarDescanso = (segundos: number) => poner(segundos > 0 ? Date.now() + segundos * 1000 : 0);
const quedan = () => Math.max(0, Math.ceil((fin - Date.now()) / 1000));

export function Descanso() {
  const hasta = useSyncExternalStore(suscribir, () => fin), [, refrescar] = useState(0);
  useEffect(() => {
    if (!hasta) return;
    const reloj = setInterval(() => {
      refrescar(n => n + 1);
      if (quedan() > 0) return;
      clearInterval(reloj);
      navigator.vibrate?.(300);
    }, 250);
    return () => clearInterval(reloj);
  }, [hasta]);
  if (!hasta) return null;
  const s = quedan();
  return <div className="barra"><div className="fila"><span className="crece">Descanso</span><span className="crono" role="timer">{s > 0 ? tiempo(s) : 'A por la siguiente'}</span>
    <Boton onClick={() => empezarDescanso(quedan() + 30)}>+30 s</Boton><Boton variante="principal" onClick={pararDescanso}>Quitar</Boton></div></div>;
}

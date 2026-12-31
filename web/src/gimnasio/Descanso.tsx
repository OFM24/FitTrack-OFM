// Cuenta atrás entre series. Usa la hora de fin, no los tics: sigue bien aunque el móvil duerma la página.
import { Boton } from '@ofm24/ui';
import { useEffect, useState, useSyncExternalStore } from 'react';
import { tiempo } from '../textos';

let fin = 0;
const oyentes = new Set<() => void>();
const poner = (cuando: number) => {
  fin = cuando;
  oyentes.forEach(o => o());
};
const suscribir = (oyente: () => void) => {
  oyentes.add(oyente);
  return () => {
    oyentes.delete(oyente);
  };
};

export const pararDescanso = () => poner(0);
export const empezarDescanso = (segundos: number) => poner(segundos > 0 ? Date.now() + segundos * 1000 : 0);
const quedan = () => Math.max(0, Math.ceil((fin - Date.now()) / 1000));

/** Lo que queda de descanso, o null si no se está descansando. */
function useDescanso() {
  const hasta = useSyncExternalStore(suscribir, () => fin);
  const [, refrescar] = useState(0);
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
  return hasta ? quedan() : null;
}

/** La cuenta y sus botones, para ponerlos donde haga falta. */
export function CuentaDescanso() {
  const s = useDescanso();
  if (s === null) return null;
  return (
    <div className="fila">
      <span className="crece">Descanso</span>
      <span className="crono" role="timer">
        {s > 0 ? tiempo(s) : 'A por la siguiente'}
      </span>
      <Boton onClick={() => empezarDescanso(quedan() + 30)}>+30 s</Boton>
      <Boton variante="principal" onClick={pararDescanso}>
        Quitar
      </Boton>
    </div>
  );
}

/** La barra fija que se ve en cualquier página. */
export const Descanso = () =>
  useDescanso() !== null && (
    <div className="barra descanso">
      <CuentaDescanso />
    </div>
  );

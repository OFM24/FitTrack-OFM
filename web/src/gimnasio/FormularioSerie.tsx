import { Boton, avisar, mensajeDe } from '@ofm24/ui';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import type { EntryView, SessionView } from '../api.gen';
import { api } from '../servidor';
import { escrito, tiempo } from '../textos';
import { empezarDescanso } from './Descanso';
import { CamposSerie, leerSerie, type SerieEscrita } from './series';

/** Lo escrito en cada ejercicio y aún sin anotar: sobrevive a salir de la página y volver. */
const borradores = new Map<string, SerieEscrita>();
export const olvidarBorradores = () => borradores.clear();

/** Se propone repetir la serie anterior o, si es la primera, lo que toca hoy. */
export function propuesta(e: EntryView): SerieEscrita {
  const previa = e.sets.at(-1), hoy = e.suggestion;
  const punto = previa ?? (hoy && { weight: hoy.weight, reps: hoy.reps, seconds: hoy.holdSeconds });
  return { peso: escrito(punto?.weight?.value || null), unidad: punto?.weight?.unit, reps: escrito(punto?.reps), tiempo: punto?.seconds ? tiempo(punto.seconds) : '', tipo: previa?.type };
}

/** En una superserie se descansa al acabar la ronda, no entre ejercicios. */
export function tocaDescansar(sesion: SessionView, e: EntryView) {
  const grupo = sesion.entries.filter(x => x.superset && x.superset === e.superset);
  return grupo.length === 0 || grupo.at(-1)!.id === e.id;
}

export function FormularioSerie({ sesion, ejercicio: e, ruta, alAnotar }: { sesion: SessionView; ejercicio: EntryView; ruta: string; alAnotar: (nueva: SessionView) => void }) {
  const [ocupado, setOcupado] = useState(false), boton = useRef<HTMLButtonElement>(null), enfocar = useRef(false);
  useEffect(() => {
    if (ocupado || !enfocar.current) return;
    enfocar.current = false;
    boton.current?.focus({ preventScroll: true }); // Anotar otra igual es pulsar otra vez.
  }, [ocupado]);
  async function anotar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (ocupado) return;
    setOcupado(true);
    try {
      const nueva = await api<SessionView>('POST', ruta + '/series', leerSerie(new FormData(evento.currentTarget)));
      borradores.delete(e.id);
      alAnotar(nueva);
      if (tocaDescansar(sesion, e)) empezarDescanso(e.target?.restSeconds ?? 90);
      enfocar.current = true;
    } catch (error) { avisar(mensajeDe(error), true); } finally { setOcupado(false); }
  }
  return <form aria-label={`Nueva serie de ${e.name}`} onSubmit={anotar} onInput={evento => borradores.set(e.id, Object.fromEntries(new FormData(evento.currentTarget)) as SerieEscrita)}>
    {/* La clave cambia con las series: los campos vuelven a proponer. */}
    <CamposSerie key={`${e.sets.length}-${e.sets.at(-1)?.id}`} carga={e.loadType} valores={borradores.get(e.id) ?? propuesta(e)} />
    <div className="fila"><Boton ref={boton} type="submit" variante="principal" disabled={ocupado}>Anotar serie</Boton></div>
  </form>;
}

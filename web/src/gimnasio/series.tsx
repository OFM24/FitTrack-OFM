import { Campo, Etiqueta, Lista } from '@ofm24/ui';
import type { ReactNode } from 'react';
import type { EffortScale, EntryView, LoadType, SetRequest, SetType, SetView, TargetView, WeightUnit } from '../api.gen';
import { useYo } from '../sesion';
import { SERIES, UNIDADES, esfuerzo, leerNumero, leerTiempo, medida, texto, tiempo } from '../textos';

const repeticiones = (o: TargetView) => (o.repMin === o.repMax ? o.repMin : `${o.repMin}–${o.repMax}`);
export function objetivo(o: TargetView) {
  const cada = o.holdSeconds ? tiempo(o.holdSeconds) : repeticiones(o);
  return `${o.sets} × ${cada}` + (o.restSeconds ? ` · descanso ${tiempo(o.restSeconds)}` : '');
}

export const ListaSeries = ({ ejercicio, botones }: { ejercicio: EntryView; botones?: (s: SetView) => ReactNode }) => (
  <ol className="series">
    {ejercicio.sets.map(s => (
      <li key={s.id} className={s.type === 'Warmup' || s.type === 'Approach' ? 'previa' : undefined}>
        <span className="numero">{s.position}</span>
        <span className="dato">{medida(s)}</span>
        {s.type !== 'Working' && <Etiqueta>{SERIES[s.type]}</Etiqueta>}
        {s.effort && <span className="suave">{esfuerzo(s.effort)}</span>}
        {s.notes && <span className="suave">{s.notes}</span>}
        {botones && <span className="fin">{botones(s)}</span>}
      </li>
    ))}
  </ol>
);

/** Lo que hay escrito en los campos de una serie, tal cual. */
export type SerieEscrita = Partial<Record<'peso' | 'unidad' | 'reps' | 'tiempo' | 'esfuerzo' | 'escala' | 'tipo', string>>;

export function CamposSerie({ carga, valores: v }: { carga: LoadType; valores: SerieEscrita }) {
  const yo = useYo();
  const porTiempo = carga === 'Time';
  const corporal = carga === 'Bodyweight';
  const peso = porTiempo ? 'Peso (opcional)' : 'Peso';
  return (
    <div className="campos">
      <Campo texto={corporal ? 'Lastre' : peso}>
        <span className="junto">
          <input
            name="peso"
            inputMode="decimal"
            autoComplete="off"
            required={!corporal && !porTiempo}
            placeholder={corporal ? '0' : ''}
            defaultValue={v.peso}
          />
          <Lista name="unidad" aria-label="Unidad" opciones={UNIDADES} defaultValue={v.unidad ?? yo.preferredUnit} />
        </span>
      </Campo>
      {porTiempo ? (
        <Campo texto="Tiempo">
          <input name="tiempo" required autoComplete="off" placeholder="1:00" defaultValue={v.tiempo} />
        </Campo>
      ) : (
        <Campo texto="Repeticiones">
          <input name="reps" inputMode="numeric" required autoComplete="off" pattern="[0-9]+" defaultValue={v.reps} />
        </Campo>
      )}
      <Campo texto="Esfuerzo (opcional)">
        <span className="junto">
          <input name="esfuerzo" inputMode="decimal" autoComplete="off" defaultValue={v.esfuerzo} />
          <Lista
            name="escala"
            aria-label="Escala de esfuerzo"
            opciones={{ Rir: 'RIR', Rpe: 'RPE' }}
            defaultValue={v.escala ?? localStorage.getItem('escala') ?? 'Rir'}
          />
        </span>
      </Campo>
      <Campo texto="Tipo">
        <Lista name="tipo" opciones={SERIES} defaultValue={v.tipo} />
      </Campo>
    </div>
  );
}

export function leerSerie(datos: FormData): SetRequest {
  const kilos = leerNumero(texto(datos, 'peso'), 'El peso');
  const grado = leerNumero(texto(datos, 'esfuerzo'), 'El esfuerzo');
  const escala = texto(datos, 'escala') as EffortScale;
  if (grado !== null) localStorage.setItem('escala', escala);
  return {
    type: texto(datos, 'tipo') as SetType,
    weight: kilos === null ? null : { value: kilos, unit: texto(datos, 'unidad') as WeightUnit },
    reps: datos.has('reps') ? Number(datos.get('reps')) : null,
    seconds: datos.has('tiempo') ? leerTiempo(texto(datos, 'tiempo')) : null,
    effort: grado === null ? null : { value: grado, scale: escala },
    notes: texto(datos, 'notas') || null
  };
}

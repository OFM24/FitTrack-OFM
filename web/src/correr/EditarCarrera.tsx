import { Boton, Campo, Icono, Lista } from '@ofm24/ui';
import { useRef, useState } from 'react';
import type { RunData, RunType, RunView } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api } from '../servidor';
import { CARRERAS, deCampo, escrito, leerNumero, leerTiempo, obligatorio, paraCampo, texto, tiempo } from '../textos';
import { aMetros } from './textos';

const kilometros = (metros: number) => escrito(Math.round(metros) / 1000);

/** Las medidas de una carrera apuntada a mano. */
export function leerMedidas(datos: FormData) {
  return {
    startedAt: deCampo(texto(datos, 'inicio')),
    meters: aMetros(obligatorio(leerNumero(texto(datos, 'km'), 'La distancia'), 'la distancia')),
    seconds: obligatorio(leerTiempo(texto(datos, 'tiempo')), 'el tiempo'),
    elevationGain: leerNumero(texto(datos, 'desnivel'), 'El desnivel'),
    averageHeartRate: leerNumero(texto(datos, 'media'), 'La FC media'),
    maxHeartRate: leerNumero(texto(datos, 'maxima'), 'La FC máxima'),
    splits: leerParciales(datos)
  } satisfies Partial<RunData>;
}

function leerParciales(datos: FormData) {
  const distancias = datos.getAll('pkm').map(String);
  return datos.getAll('ptiempo').map((escrito, i) => ({
    meters: aMetros(obligatorio(leerNumero(distancias[i] ?? '', 'El parcial'), 'la distancia de un parcial')),
    seconds: obligatorio(leerTiempo(String(escrito), 'El parcial'), 'el tiempo de un parcial')
  }));
}

export function EditarCarrera({ carrera: c, alGuardar }: { carrera?: RunView; alGuardar: () => Promise<unknown> }) {
  // La distancia, el tiempo y las pulsaciones de Strava se corrigen allí.
  const medible = !c || c.source === 'Manual';
  const guardar = async (datos: FormData) => {
    const carrera: RunData = {
      title: texto(datos, 'titulo') || null,
      type: texto(datos, 'tipo') as RunType,
      notes: texto(datos, 'notas') || null,
      ...(medible ? leerMedidas(datos) : { startedAt: c.startedAt, meters: c.meters, seconds: c.seconds })
    };
    await api(c ? 'PUT' : 'POST', '/carreras' + (c ? `/${c.id}` : ''), carrera);
    await alGuardar();
  };
  return (
    <Dialogo titulo={c ? 'Editar carrera' : 'Apuntar carrera'} boton="Guardar" enviar={guardar}>
      <div className="campos">
        <Campo texto="Título (opcional)">
          <input name="titulo" autoComplete="off" maxLength={150} defaultValue={c?.title} />
        </Campo>
        <Campo texto="Tipo">
          <Lista name="tipo" opciones={CARRERAS} defaultValue={c?.type} />
        </Campo>
      </div>
      {medible ? (
        <>
          <Medidas carrera={c} />
          <Parciales carrera={c} />
        </>
      ) : (
        <p className="suave">La distancia, el tiempo y las pulsaciones vienen de Strava: corrígelos allí.</p>
      )}
      <Campo texto="Notas">
        <textarea name="notas" maxLength={2000} defaultValue={c?.notes ?? ''} />
      </Campo>
    </Dialogo>
  );
}

function Medidas({ carrera: c }: { carrera: RunView | undefined }) {
  const inicio = c ? new Date(c.startedAt) : new Date(Date.now() - 36e5);
  return (
    <>
      <Campo texto="Cuándo empezó">
        <input name="inicio" type="datetime-local" required defaultValue={paraCampo(inicio)} />
      </Campo>
      <div className="campos">
        <Campo texto="Distancia (km)">
          <input name="km" inputMode="decimal" autoComplete="off" required defaultValue={c && kilometros(c.meters)} />
        </Campo>
        <Campo texto="Tiempo">
          <input name="tiempo" autoComplete="off" required placeholder="45:30" defaultValue={c && tiempo(c.seconds)} />
        </Campo>
        <Campo texto="Desnivel (m)">
          <input name="desnivel" inputMode="decimal" autoComplete="off" defaultValue={escrito(c?.elevationGain)} />
        </Campo>
        <Campo texto="FC media">
          <input name="media" inputMode="numeric" autoComplete="off" defaultValue={escrito(c?.averageHeartRate)} />
        </Campo>
        <Campo texto="FC máxima">
          <input name="maxima" inputMode="numeric" autoComplete="off" defaultValue={escrito(c?.maxHeartRate)} />
        </Campo>
      </div>
    </>
  );
}

function Parciales({ carrera: c }: { carrera: RunView | undefined }) {
  const [parciales, setParciales] = useState(() =>
    (c?.splits ?? []).map((s, clave) => ({ clave, km: kilometros(s.meters), tiempo: tiempo(s.seconds) }))
  );
  const siguiente = useRef(parciales.length);
  const anadir = () => setParciales(ps => [...ps, { clave: siguiente.current++, km: '1', tiempo: '' }]);
  return (
    <details open={(c?.splits.length ?? 0) > 0}>
      <summary>Parciales</summary>
      <div className="bloque">
        {parciales.map(p => (
          <div key={p.clave} className="partes">
            <Campo texto="Km">
              <input name="pkm" inputMode="decimal" required defaultValue={p.km} />
            </Campo>
            <Campo texto="Tiempo">
              <input name="ptiempo" required placeholder="5:00" defaultValue={p.tiempo} />
            </Campo>
            <Boton variante="solo" aria-label="Quitar parcial" onClick={() => setParciales(ps => ps.filter(x => x !== p))}>
              <Icono nombre="borrar" />
            </Boton>
          </div>
        ))}
      </div>
      <Boton variante="enlace" onClick={anadir}>
        <Icono nombre="mas" />
        Añadir parcial
      </Boton>
    </details>
  );
}

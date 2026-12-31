import { Boton, Cifras, Icono, Tabla, numero, useDialogo } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import { Confirmar } from '../dialogos';
import { api, consultas } from '../servidor';
import { CARRERAS, fecha, hora, tiempo } from '../textos';
import { EditarCarrera } from './EditarCarrera';
import { km, ritmo } from './textos';

export function Carrera() {
  const { id = '' } = useParams();
  const { data: c, refetch } = useSuspenseQuery(consultas.carrera(id));
  const navegar = useNavigate();
  const [dialogo, abrir] = useDialogo();
  const mejor = Math.min(...c.splits.filter(s => s.meters >= 500).map(s => s.paceSeconds));
  return (
    <>
      <Link to="/correr">Todas las carreras</Link>
      <div className="fila">
        <div className="crece">
          <h1>{c.title}</h1>
          <p className="suave">
            {CARRERAS[c.type]} · {fecha(c.startedAt)} a las {hora(c.startedAt)}
          </p>
        </div>
        <Boton onClick={() => abrir(<EditarCarrera carrera={c} alGuardar={refetch} />)}>
          <Icono nombre="editar" />
          Editar
        </Boton>
        <Boton
          variante="peligro"
          onClick={() =>
            abrir(
              <Confirmar
                titulo="Borrar la carrera"
                boton="Borrar"
                enviar={async () => {
                  await api('DELETE', `/carreras/${id}`);
                  await navegar('/correr');
                }}
                texto={
                  c.source === 'Manual'
                    ? 'Dejará de contar para tus récords.'
                    : 'Dejará de contar para tus récords y no volverá a importarse. En Strava seguirá igual.'
                }
              />
            )
          }
        >
          Borrar
        </Boton>
      </div>
      <Cifras
        datos={[
          ['Distancia', km(c.meters), 'km'],
          ['Tiempo', tiempo(c.seconds)],
          ['Ritmo', tiempo(c.paceSeconds), '/km'],
          c.elevationGain !== null && ['Desnivel', numero(c.elevationGain, 0), 'm'],
          c.averageHeartRate && ['FC media', c.averageHeartRate, 'ppm'],
          c.maxHeartRate && ['FC máxima', c.maxHeartRate, 'ppm']
        ]}
      />
      {(c.heartRateZone || c.paceZone) && (
        <p className="suave">
          {[c.heartRateZone && `Zona ${c.heartRateZone} de pulsaciones`, c.paceZone && `Zona ${c.paceZone} de ritmo`]
            .filter(Boolean)
            .join(' · ')}
        </p>
      )}
      {c.notes && <p>{c.notes}</p>}
      {c.externalActivityId && (
        <p>
          <a href={`https://www.strava.com/activities/${c.externalActivityId}`} target="_blank" rel="noopener noreferrer">
            Ver en Strava
          </a>
        </p>
      )}
      {c.splits.length > 0 && (
        <Tabla movil="tabla" columnas={['Parcial', 'Distancia', 'Tiempo', 'Ritmo', 'FC media']}>
          {c.splits.map(s => (
            <tr key={s.number}>
              <td>{s.number}</td>
              <td>{km(s.meters)} km</td>
              <td>{tiempo(s.seconds)}</td>
              <td className={s.paceSeconds === mejor ? 'clave' : undefined}>
                {ritmo(s.paceSeconds)}
                {s.paceSeconds === mejor && <span className="solo-grande"> (el más rápido)</span>}
              </td>
              <td>{s.averageHeartRate ?? '—'}</td>
            </tr>
          ))}
        </Tabla>
      )}
      {dialogo}
    </>
  );
}

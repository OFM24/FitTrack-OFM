import { Boton, Campo, Cifras, Etiqueta, Icono, clases, numero, useDialogo } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { Link, Navigate, useNavigate, useParams } from 'react-router';
import type { SessionView } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api, consultas } from '../servidor';
import { MUSCULOS, UNIDADES, fecha, hora, nombreRecord, texto, valorRecord } from '../textos';
import { ListaSeries } from './series';

export function duracion(inicio: string, fin: string) {
  const m = Math.round((Date.parse(fin) - Date.parse(inicio)) / 60000);
  if (m < 1) return 'menos de 1 min';
  return m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${m % 60} min`;
}

export function Sesion() {
  const { id = '' } = useParams();
  const { data: s } = useSuspenseQuery(consultas.sesion(id));
  const [dialogo, abrir] = useDialogo();
  const u = UNIDADES[s.unit];
  if (s.status === 'InProgress' || !s.finishedAt) return <Navigate to="/entrenar" replace />;
  const nuevos = s.records.filter(r => r.previous !== null);
  return (
    <>
      <Link to="/historial">Todas las sesiones</Link>
      <div className="fila">
        <div className="crece">
          <h1>{s.name}</h1>
          <p className="suave">
            {fecha(s.startedAt)}, de {hora(s.startedAt)} a {hora(s.finishedAt)}
          </p>
        </div>
        {s.status === 'Cancelled' ? (
          <Etiqueta>Cancelada</Etiqueta>
        ) : (
          <Boton onClick={() => abrir(<Reabrir sesion={s} />)}>Reabrir para corregir</Boton>
        )}
      </div>
      {nuevos.length > 0 && (
        <div className="panel relleno bloque">
          <h2>
            <Icono nombre="trofeo" /> {nuevos.length === 1 ? 'Un récord nuevo' : `${nuevos.length} récords nuevos`}
          </h2>
          <ul className="series">
            {nuevos.map(r => (
              <li key={`${r.kind}${r.exerciseId}`}>
                <span className="dato">{nombreRecord(r)}</span>
                {valorRecord(r)}, antes {valorRecord(r, r.previous!)}
              </li>
            ))}
          </ul>
        </div>
      )}
      <Cifras
        datos={[
          ['Duración', duracion(s.startedAt, s.finishedAt)],
          ['Volumen', numero(s.volume, 0), u],
          ['Series', s.entries.reduce((n, e) => n + e.sets.length, 0)]
        ]}
      />
      {s.muscles.length > 0 && (
        <p className="suave">
          Volumen por músculo: {s.muscles.map(m => `${MUSCULOS[m.muscle].toLowerCase()} ${numero(m.volume, 0)} ${u}`).join(', ')}
        </p>
      )}
      {s.notes && <p>{s.notes}</p>}
      {s.entries.map(e => (
        <section key={e.id} className={clases('panel relleno bloque ejercicio', e.superset !== null && 'unido')}>
          <div className="fila">
            <h2 className="crece">
              <Link to={`/ejercicios/${e.exerciseId}`}>{e.name}</Link>
            </h2>
            {e.superset && <Etiqueta fuerte>Superserie {e.superset}</Etiqueta>}
            {e.volume > 0 && (
              <span className="suave">
                {numero(e.volume, 0)} {u}
              </span>
            )}
          </div>
          {e.notes && <p>{e.notes}</p>}
          {e.sets.length > 0 ? <ListaSeries ejercicio={e} /> : <p className="suave">Sin series.</p>}
        </section>
      ))}
      {dialogo}
    </>
  );
}

function Reabrir({ sesion }: { sesion: SessionView }) {
  const navegar = useNavigate();
  return (
    <Dialogo
      titulo="Reabrir la sesión"
      boton="Reabrir"
      enviar={async datos => {
        await api('POST', `/sesiones/${sesion.id}/reabrir`, { reason: texto(datos, 'motivo') });
        await navegar('/entrenar');
      }}
    >
      <p className="suave">Sus récords dejan de contar hasta que la termines otra vez.</p>
      <Campo texto="Motivo">
        <input name="motivo" required maxLength={300} placeholder="Anoté mal un peso" />
      </Campo>
    </Dialogo>
  );
}

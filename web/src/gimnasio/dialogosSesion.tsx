import { Boton, Campo, Casilla, Icono, useCerrar, type Metodo } from '@ofm24/ui';
import type { EntryView, SessionView, SetView } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api } from '../servidor';
import { deCampo, escrito, paraCampo, texto, tiempo } from '../textos';
import { CamposSerie, leerSerie } from './series';

/** Cambia algo de la sesión en curso. El servidor la devuelve entera, ya recalculada. */
export type Pedir = (metodo: Metodo, resto: string, cuerpo?: unknown) => Promise<void>;

function BorrarSerie({ borrar }: { borrar: () => Promise<void> }) {
  const cerrar = useCerrar();
  return (
    <div>
      <Boton
        variante="peligro"
        onClick={async () => {
          await borrar();
          cerrar();
        }}
      >
        <Icono nombre="borrar" />
        Borrar esta serie
      </Boton>
    </div>
  );
}

export const Corregir = ({
  ejercicio: e,
  serie: s,
  pedir,
  borrable
}: {
  ejercicio: EntryView;
  serie: SetView;
  pedir: Pedir;
  borrable?: boolean;
}) => (
  <Dialogo
    titulo={`Serie ${s.position} de ${e.name}`}
    boton="Guardar"
    enviar={datos => pedir('PUT', `/ejercicios/${e.id}/series/${s.id}`, leerSerie(datos))}
  >
    <CamposSerie
      carga={e.loadType}
      valores={{
        peso: escrito(s.weight?.value),
        unidad: s.weight?.unit,
        reps: escrito(s.reps),
        tiempo: s.seconds ? tiempo(s.seconds) : '',
        esfuerzo: escrito(s.effort?.value),
        escala: s.effort?.scale,
        tipo: s.type
      }}
    />
    <Campo texto="Nota">
      <input name="notas" maxLength={300} defaultValue={s.notes ?? ''} />
    </Campo>
    {borrable && <BorrarSerie borrar={() => pedir('DELETE', `/ejercicios/${e.id}/series/${s.id}`)} />}
  </Dialogo>
);

export const Anotar = ({ ejercicio: e, enviar }: { ejercicio: EntryView; enviar: (notas: string | null) => unknown }) => (
  <Dialogo titulo={`Notas de ${e.name}`} boton="Guardar" enviar={datos => enviar(texto(datos, 'notas') || null)}>
    <Campo texto="Notas">
      <textarea name="notas" maxLength={500} defaultValue={e.notes ?? ''} />
    </Campo>
  </Dialogo>
);

export const Describir = ({ sesion: s, pedir }: { sesion: SessionView; pedir: Pedir }) => (
  <Dialogo
    titulo="Nombre y notas"
    boton="Guardar"
    enviar={datos => pedir('PUT', '', { name: texto(datos, 'nombre'), notes: texto(datos, 'notas') || null })}
  >
    <Campo texto="Nombre">
      <input name="nombre" required maxLength={100} defaultValue={s.name} />
    </Campo>
    <Campo texto="Notas">
      <textarea name="notas" maxLength={2000} defaultValue={s.notes ?? ''} />
    </Campo>
  </Dialogo>
);

export const Agrupar = ({ sesion, pedir }: { sesion: SessionView; pedir: Pedir }) => (
  <Dialogo
    titulo="Hacer una superserie"
    boton="Agrupar"
    enviar={datos => pedir('POST', '/superseries', { entries: datos.getAll('ejercicio') })}
  >
    <p className="suave">Marca los ejercicios que haces seguidos, sin descansar entre ellos.</p>
    {sesion.entries.map(e => (
      <Casilla key={e.id} name="ejercicio" value={e.id} texto={e.name} />
    ))}
  </Dialogo>
);

export function Terminar({ sesion, alTerminar }: { sesion: SessionView; alTerminar: () => Promise<void> }) {
  const inicio = new Date(sesion.startedAt);
  const pasado = Date.now() - inicio.getTime() > 6 * 36e5;
  const propuesta = paraCampo(pasado ? new Date(inicio.getTime() + 36e5) : new Date());
  return (
    <Dialogo
      titulo="Terminar el entrenamiento"
      boton="Terminar"
      enviar={async datos => {
        // Sin cambiar la hora propuesta se envía vacía: el campo pierde los segundos y podría quedar antes del inicio.
        const elegida = texto(datos, 'fin');
        const original = texto(datos, 'propuesta');
        await api('POST', `/sesiones/${sesion.id}/terminar`, { finishedAt: !pasado && elegida === original ? null : deCampo(elegida) });
        await alTerminar();
      }}
    >
      <input type="hidden" name="propuesta" defaultValue={propuesta} />
      <Campo texto="Hora de fin">
        <input type="datetime-local" name="fin" required defaultValue={propuesta} />
      </Campo>
      <p className="suave pequeno">Los ejercicios sin series se quedan en la sesión, pero no cuentan.</p>
    </Dialogo>
  );
}

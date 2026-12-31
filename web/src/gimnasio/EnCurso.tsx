import { Boton, Cifras, Etiqueta, Icono, Vacio, clases, fechaCorta, numero, useDialogo, useMovil, type NombreIcono } from '@ofm24/ui';
import { useQueryClient } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { Link, useNavigate } from 'react-router';
import type { EntryView, SessionView } from '../api.gen';
import { Confirmar } from '../dialogos';
import { api, consultas } from '../servidor';
import { UNIDADES, consejo, hora, medida } from '../textos';
import { pararDescanso } from './Descanso';
import { Agrupar, Anotar, Corregir, Describir, Terminar, type Pedir } from './dialogosSesion';
import { ElegirEjercicio } from './ElegirEjercicio';
import { EnCursoMovil } from './EnCursoMovil';
import { FormularioSerie, olvidarBorradores } from './FormularioSerie';
import { ListaSeries, objetivo } from './series';

/** Lo que se puede hacer con la sesión en curso, igual en grande que en el móvil. */
export interface Acciones {
  pedir: Pedir;
  refrescar: (nueva: SessionView) => void;
  abrir: (dialogo: ReactNode) => void;
  describir: () => void;
  terminar: () => void;
  cancelar: () => void;
  agrupar: () => void;
  anadir: () => Promise<void>;
}

export function EnCurso({ sesion }: { sesion: SessionView }) {
  const cliente = useQueryClient();
  const navegar = useNavigate();
  const [dialogo, abrir] = useDialogo();
  const movil = useMovil();
  const ruta = `/sesiones/${sesion.id}`;
  const refrescar = (nueva: SessionView) => {
    cliente.setQueryData(consultas.activa.queryKey, nueva);
  };
  const pedir: Pedir = async (metodo, resto, cuerpo) => refrescar(await api<SessionView>(metodo, ruta + resto, cuerpo));
  /** Primero se cambia de página: si no, se vería un instante la pantalla de empezar. */
  const salir = async (destino: string) => {
    pararDescanso();
    olvidarBorradores();
    await navegar(destino);
    cliente.removeQueries({ queryKey: consultas.activa.queryKey, exact: true });
  };
  const acciones: Acciones = {
    pedir,
    refrescar,
    abrir,
    describir: () => abrir(<Describir sesion={sesion} pedir={pedir} />),
    terminar: () => abrir(<Terminar sesion={sesion} alTerminar={() => salir(`/historial/${sesion.id}`)} />),
    agrupar: () => abrir(<Agrupar sesion={sesion} pedir={pedir} />),
    cancelar: () =>
      abrir(
        <Confirmar
          titulo="Cancelar el entrenamiento"
          texto="No contará para tu volumen ni tus récords, y no se podrá recuperar."
          boton="Cancelar el entrenamiento"
          enviar={async () => {
            await api('POST', ruta + '/cancelar', {});
            await salir('/historial');
          }}
        />
      ),
    anadir: async () => {
      const ejercicios = await cliente.fetchQuery(consultas.ejercicios);
      abrir(<ElegirEjercicio ejercicios={ejercicios} alElegir={e => pedir('POST', '/ejercicios', { exerciseId: e.id })} />);
    }
  };
  return (
    <>
      {movil ? <EnCursoMovil sesion={sesion} acciones={acciones} /> : <EnCursoGrande sesion={sesion} acciones={acciones} />}
      {dialogo}
    </>
  );
}

function EnCursoGrande({ sesion, acciones }: { sesion: SessionView; acciones: Acciones }) {
  return (
    <>
      <div className="fila">
        <div className="crece">
          <h1>{sesion.name}</h1>
          <p className="suave">
            Empezó {fechaCorta(sesion.startedAt)} a las {hora(sesion.startedAt)}
          </p>
        </div>
        <Boton onClick={acciones.describir}>Nombre y notas</Boton>
        <Boton variante="principal" onClick={acciones.terminar}>
          <Icono nombre="hecho" />
          Terminar
        </Boton>
      </div>
      {sesion.reopenReason && <div className="panel aviso">Sesión reabierta: {sesion.reopenReason}</div>}
      <Cifras
        datos={[
          ['Series', sesion.entries.reduce((n, e) => n + e.sets.length, 0)],
          ['Volumen', numero(sesion.volume, 0), UNIDADES[sesion.unit]]
        ]}
      />
      {sesion.notes && <p>{sesion.notes}</p>}
      {sesion.entries.map((e, i) => (
        <Ejercicio key={e.id} sesion={sesion} ejercicio={e} indice={i} acciones={acciones} />
      ))}
      {sesion.entries.length === 0 && (
        <Vacio icono="pesa">
          <p>Añade el primer ejercicio para empezar a anotar series.</p>
        </Vacio>
      )}
      <div className="fila">
        <Boton onClick={acciones.anadir}>
          <Icono nombre="mas" />
          Añadir ejercicio
        </Boton>
        {sesion.entries.length > 1 && (
          <Boton onClick={acciones.agrupar}>
            <Icono nombre="unir" />
            Hacer superserie
          </Boton>
        )}
        <Boton variante="peligro" onClick={acciones.cancelar}>
          Cancelar entrenamiento
        </Boton>
      </div>
    </>
  );
}

function Ejercicio({
  sesion,
  ejercicio: e,
  indice,
  acciones: { pedir, refrescar, abrir }
}: {
  sesion: SessionView;
  ejercicio: EntryView;
  indice: number;
  acciones: Acciones;
}) {
  const base = `/ejercicios/${e.id}`;
  const nombre = `«${e.name}»`;
  const boton = (icono: NombreIcono, titulo: string, alPulsar: () => unknown, disabled = false) => (
    <Boton variante="solo" aria-label={`${titulo} ${nombre}`} title={titulo} disabled={disabled} onClick={alPulsar}>
      <Icono nombre={icono} />
    </Boton>
  );
  const quitar = () => pedir('DELETE', base);
  return (
    <section className={clases('panel ejercicio', e.superset !== null && 'unido')}>
      <div className="relleno bloque">
        <div className="fila">
          <h2 className="crece">
            <Link to={`/ejercicios/${e.exerciseId}`}>{e.name}</Link>
          </h2>
          {e.superset && <Etiqueta fuerte>Superserie {e.superset}</Etiqueta>}
          <div>
            {boton('subir', 'Subir', () => pedir('PUT', base + '/posicion', { position: indice }), indice === 0)}
            {boton(
              'bajar',
              'Bajar',
              () => pedir('PUT', base + '/posicion', { position: indice + 2 }),
              indice === sesion.entries.length - 1
            )}
            {e.superset && boton('separar', 'Sacar de la superserie', () => pedir('DELETE', base + '/superserie'))}
            {boton('editar', 'Notas de', () => abrir(<Anotar ejercicio={e} enviar={notes => pedir('PUT', base + '/notas', { notes })} />))}
            {boton(
              'borrar',
              'Quitar',
              e.sets.length === 0
                ? quitar
                : () =>
                    abrir(
                      <Confirmar
                        titulo="Quitar ejercicio"
                        texto={`Se borrarán las ${e.sets.length} series anotadas de ${nombre}.`}
                        boton="Quitar"
                        enviar={quitar}
                      />
                    )
            )}
          </div>
        </div>
        {e.target && <p className="suave">Objetivo: {objetivo(e.target)}</p>}
        {e.notes && <p>{e.notes}</p>}
        {e.suggestion && (
          <p className="consejo">
            <strong>Hoy: {consejo(e.suggestion)}</strong>. {e.suggestion.reason}
          </p>
        )}
        {e.last && (
          <p className="suave pequeno">
            Última vez:{' '}
            {e.last
              .filter(s => s.type !== 'Warmup')
              .map(medida)
              .join(', ') || 'solo calentamiento'}
          </p>
        )}
        {e.sets.length > 0 && (
          <ListaSeries
            ejercicio={e}
            botones={s => (
              <>
                {boton('editar', `Corregir la serie ${s.position} de`, () => abrir(<Corregir ejercicio={e} serie={s} pedir={pedir} />))}
                {boton('borrar', `Borrar la serie ${s.position} de`, () => pedir('DELETE', `${base}/series/${s.id}`))}
              </>
            )}
          />
        )}
      </div>
      <div className="relleno">
        <FormularioSerie sesion={sesion} ejercicio={e} alAnotar={refrescar} />
      </div>
    </section>
  );
}

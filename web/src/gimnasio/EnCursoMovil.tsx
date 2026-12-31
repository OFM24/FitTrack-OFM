// Entrenar con el móvil: un ejercicio cada vez, números grandes y el botón de anotar siempre al alcance del pulgar.
import { Boton, Campo, Contador, Etiqueta, Icono, Lista, Menu, Vacio, clases, numero } from '@ofm24/ui';
import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import type { EntryView, SessionView, WeightUnit } from '../api.gen';
import { Confirmar } from '../dialogos';
import { useYo } from '../sesion';
import { SERIES, UNIDADES, consejo, esfuerzo, leerTiempo, medida, tiempo } from '../textos';
import { CuentaDescanso } from './Descanso';
import { Anotar, Corregir } from './dialogosSesion';
import type { Acciones } from './EnCurso';
import { useAnotar } from './FormularioSerie';
import { completo, hechas, pendiente, progreso, trasAnotar } from './progreso';
import { objetivo } from './series';

/** Mientras se entrena, el móvil no apaga la pantalla. Si no se puede, no pasa nada. */
function usePantallaEncendida() {
  useEffect(() => {
    let bloqueo: WakeLockSentinel | undefined;
    let fuera = false;
    const pedir = () => {
      if (document.visibilityState === 'visible')
        navigator.wakeLock
          ?.request('screen')
          .then(b => {
            if (fuera) void b.release();
            else bloqueo = b;
          })
          .catch(() => {});
    };
    pedir();
    document.addEventListener('visibilitychange', pedir); // Al cambiar de aplicación se pierde.
    return () => {
      fuera = true;
      document.removeEventListener('visibilitychange', pedir);
      void bloqueo?.release();
    };
  }, []);
}

export function EnCursoMovil({ sesion, acciones }: { sesion: SessionView; acciones: Acciones }) {
  usePantallaEncendida();
  const [elegido, setElegido] = useState<string | null>(null);
  const { entries } = sesion;
  const series = entries.reduce((n, e) => n + e.sets.length, 0);
  const abierto = entries.find(e => e.id === elegido) ?? pendiente(sesion) ?? entries.at(-1);
  const tarjeta = useRef<HTMLElement>(null);
  const primera = useRef(true);
  useLayoutEffect(() => {
    if (!primera.current) tarjeta.current?.scrollIntoView({ block: 'start' });
    primera.current = false;
  }, [abierto?.id]);
  // Al añadir uno, es el que se va a hacer.
  const cuantos = useRef(entries.length);
  useEffect(() => {
    if (entries.length > cuantos.current) setElegido(entries.at(-1)!.id);
    cuantos.current = entries.length;
  }, [entries]);

  return (
    <div className="entreno">
      <header className="fila">
        <Link className="atras" to="/" aria-label="Volver al inicio">
          <Icono nombre="volver" />
        </Link>
        <div className="crece">
          <h1>{sesion.name}</h1>
          <p className="suave pequeno">
            {series} {series === 1 ? 'serie' : 'series'} · {numero(sesion.volume, 0)} {UNIDADES[sesion.unit]}
          </p>
        </div>
        <Boton onClick={acciones.terminar}>Terminar</Boton>
        <Menu
          etiqueta="Más acciones del entrenamiento"
          opciones={[
            { texto: 'Nombre y notas', icono: 'editar', alPulsar: acciones.describir },
            entries.length > 1 && { texto: 'Hacer superserie', icono: 'unir', alPulsar: acciones.agrupar },
            { texto: 'Cancelar entrenamiento', icono: 'borrar', peligro: true, alPulsar: acciones.cancelar }
          ]}
        />
      </header>
      {sesion.reopenReason && <div className="panel aviso">Sesión reabierta: {sesion.reopenReason}</div>}
      {sesion.notes && <p>{sesion.notes}</p>}
      {entries.length === 0 && (
        <Vacio icono="pesa">
          <p>Añade el primer ejercicio para empezar a anotar series.</p>
        </Vacio>
      )}
      {entries.map((e, i) =>
        e === abierto ? (
          <section key={e.id} ref={tarjeta} className={clases('panel abierto', e.superset !== null && 'unido')}>
            <Abierto sesion={sesion} ejercicio={e} indice={i} acciones={acciones} elegir={setElegido} />
          </section>
        ) : (
          <button
            key={e.id}
            type="button"
            className={clases('panel plegado', e.superset !== null && 'unido')}
            onClick={() => setElegido(e.id)}
          >
            <span className="crece">
              <strong>{e.name}</strong>
              {e.superset !== null && <span className="suave pequeno">Superserie {e.superset}</span>}
            </span>
            <span className="suave">{progreso(e)}</span>
            <Icono nombre={completo(e) ? 'hecho' : 'seguir'} {...(completo(e) ? { titulo: 'Completo' } : {})} />
          </button>
        )
      )}
      <Boton onClick={acciones.anadir}>
        <Icono nombre="mas" />
        Añadir ejercicio
      </Boton>
      {!abierto && (
        <div className="accion">
          <CuentaDescanso />
          <Boton variante="principal" onClick={acciones.anadir}>
            Añadir ejercicio
          </Boton>
        </div>
      )}
    </div>
  );
}

function Abierto({
  sesion,
  ejercicio: e,
  indice,
  acciones: { pedir, refrescar, abrir },
  elegir
}: {
  sesion: SessionView;
  ejercicio: EntryView;
  indice: number;
  acciones: Acciones;
  elegir: (id: string) => void;
}) {
  const base = `/ejercicios/${e.id}`;
  const navegar = useNavigate();
  const quitar = () => pedir('DELETE', base);
  return (
    <>
      <div className="fila">
        <h2 className="crece">{e.name}</h2>
        <Menu
          etiqueta={`Más acciones de «${e.name}»`}
          opciones={[
            { texto: 'Ver mi evolución', icono: 'trofeo', alPulsar: () => navegar(`/ejercicios/${e.exerciseId}`) },
            {
              texto: 'Notas',
              icono: 'editar',
              alPulsar: () => abrir(<Anotar ejercicio={e} enviar={notes => pedir('PUT', base + '/notas', { notes })} />)
            },
            indice > 0 && { texto: 'Subir', icono: 'subir', alPulsar: () => pedir('PUT', base + '/posicion', { position: indice }) },
            indice < sesion.entries.length - 1 && {
              texto: 'Bajar',
              icono: 'bajar',
              alPulsar: () => pedir('PUT', base + '/posicion', { position: indice + 2 })
            },
            e.superset !== null && {
              texto: 'Sacar de la superserie',
              icono: 'separar',
              alPulsar: () => pedir('DELETE', base + '/superserie')
            },
            {
              texto: 'Quitar',
              icono: 'borrar',
              peligro: true,
              alPulsar: () =>
                e.sets.length === 0
                  ? quitar()
                  : abrir(
                      <Confirmar
                        titulo="Quitar ejercicio"
                        texto={`Se borrarán las ${e.sets.length} series anotadas de «${e.name}».`}
                        boton="Quitar"
                        enviar={quitar}
                      />
                    )
            }
          ]}
        />
      </div>
      <p className="suave pequeno">
        {[e.superset !== null && `Superserie ${e.superset}`, e.target && objetivo(e.target)].filter(Boolean).join(' · ')}
      </p>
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
        <ol className="hechas">
          {e.sets.map(s => (
            <li key={s.id}>
              <button
                type="button"
                aria-label={`Corregir la serie ${s.position}: ${medida(s)}`}
                onClick={() => abrir(<Corregir ejercicio={e} serie={s} pedir={pedir} borrable />)}
              >
                <span className="suave">{s.position}</span>
                <strong>{medida(s)}</strong>
                {s.type !== 'Working' && <Etiqueta>{SERIES[s.type]}</Etiqueta>}
                {s.effort && <span className="suave">{esfuerzo(s.effort)}</span>}
                <Icono nombre="editar" />
              </button>
            </li>
          ))}
        </ol>
      )}
      <Anotador
        key={e.id}
        sesion={sesion}
        ejercicio={e}
        siguiente={completo(e) ? pendiente(sesion, indice) : undefined}
        elegir={elegir}
        alAnotar={nueva => {
          refrescar(nueva);
          elegir(trasAnotar(nueva, e));
        }}
      />
    </>
  );
}

function Anotador({
  sesion,
  ejercicio: e,
  siguiente,
  elegir,
  alAnotar
}: {
  sesion: SessionView;
  ejercicio: EntryView;
  siguiente: EntryView | undefined;
  elegir: (id: string) => void;
  alAnotar: (nueva: SessionView) => void;
}) {
  const { ocupado, boton, clave, valores: v, formulario } = useAnotar({ sesion, ejercicio: e, alAnotar });
  const yo = useYo();
  const [unidad, setUnidad] = useState((v.unidad ?? yo.preferredUnit) as WeightUnit);
  const porTiempo = e.loadType === 'Time';
  const corporal = e.loadType === 'Bodyweight';
  const peso = corporal ? 'Lastre' : 'Peso';
  const contadorPeso = (
    <Campo texto={`${peso} (${UNIDADES[unidad]})`}>
      <Contador
        nombre={peso}
        name="peso"
        paso={unidad === 'Lb' ? 5 : 2.5}
        required={!corporal && !porTiempo}
        placeholder="0"
        defaultValue={v.peso}
      />
    </Campo>
  );
  return (
    <form {...formulario}>
      <div key={clave} className="bloque">
        {!porTiempo && contadorPeso}
        {porTiempo ? (
          <Campo texto="Tiempo">
            <Contador
              nombre="Tiempo"
              name="tiempo"
              paso={5}
              leer={leerTiempo}
              escribir={tiempo}
              inputMode="text"
              required
              placeholder="1:00"
              defaultValue={v.tiempo}
            />
          </Campo>
        ) : (
          <Campo texto="Repeticiones">
            <Contador
              nombre="Repeticiones"
              name="reps"
              paso={1}
              minimo={1}
              inputMode="numeric"
              pattern="[0-9]+"
              required
              defaultValue={v.reps}
            />
          </Campo>
        )}
        <details>
          <summary>Esfuerzo, tipo y unidad</summary>
          <div className="bloque">
            {porTiempo && contadorPeso}
            <div className="campos">
              <Campo texto="Esfuerzo">
                <input name="esfuerzo" inputMode="decimal" autoComplete="off" defaultValue={v.esfuerzo} />
              </Campo>
              <Campo texto="Escala">
                <Lista
                  name="escala"
                  opciones={{ Rir: 'RIR', Rpe: 'RPE' }}
                  defaultValue={v.escala ?? localStorage.getItem('escala') ?? 'Rir'}
                />
              </Campo>
              <Campo texto="Tipo">
                <Lista name="tipo" opciones={SERIES} defaultValue={v.tipo} />
              </Campo>
              <Campo texto="Unidad">
                <Lista name="unidad" opciones={UNIDADES} value={unidad} onChange={x => setUnidad(x.target.value as WeightUnit)} />
              </Campo>
            </div>
          </div>
        </details>
      </div>
      <div className="accion">
        <CuentaDescanso />
        <div className="fila">
          {siguiente && (
            <Boton variante="principal" className="crece" onClick={() => elegir(siguiente.id)}>
              Siguiente: {siguiente.name}
            </Boton>
          )}
          <Boton
            ref={boton}
            type="submit"
            {...(siguiente ? {} : { variante: 'principal' as const, className: 'crece' })}
            disabled={ocupado}
          >
            {siguiente ? 'Otra serie' : `Anotar serie ${hechas(e) + 1}`}
          </Boton>
        </div>
      </div>
    </form>
  );
}

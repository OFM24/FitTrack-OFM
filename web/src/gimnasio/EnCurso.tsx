import { Boton, Campo, Casilla, Cifras, Etiqueta, Icono, Vacio, clases, fechaCorta, numero, useDialogo, type Metodo, type NombreIcono } from '@ofm24/ui';
import { useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router';
import type { EntryView, SessionView, SetView } from '../api.gen';
import { Confirmar, Dialogo } from '../dialogos';
import { api, consultas } from '../servidor';
import { UNIDADES, consejo, deCampo, escrito, hora, medida, paraCampo, texto, tiempo } from '../textos';
import { pararDescanso } from './Descanso';
import { ElegirEjercicio } from './ElegirEjercicio';
import { FormularioSerie, olvidarBorradores } from './FormularioSerie';
import { CamposSerie, ListaSeries, leerSerie, objetivo } from './series';

type Pedir = (metodo: Metodo, resto: string, cuerpo?: unknown) => Promise<void>;

export function EnCurso({ sesion }: { sesion: SessionView }) {
  const cliente = useQueryClient(), navegar = useNavigate(), [dialogo, abrir] = useDialogo(), ruta = `/sesiones/${sesion.id}`;
  const refrescar = (nueva: SessionView) => { cliente.setQueryData(consultas.activa.queryKey, nueva); };
  // Cada cambio devuelve la sesión entera ya recalculada.
  const pedir: Pedir = async (metodo, resto, cuerpo) => refrescar(await api<SessionView>(metodo, ruta + resto, cuerpo));
  /** Primero se cambia de página: si no, se vería un instante la pantalla de empezar. */
  const salir = async (destino: string) => {
    pararDescanso();
    olvidarBorradores();
    await navegar(destino);
    cliente.removeQueries({ queryKey: consultas.activa.queryKey, exact: true });
  };
  return <>
    <div className="fila"><div className="crece"><h1>{sesion.name}</h1><p className="suave">Empezó {fechaCorta(sesion.startedAt)} a las {hora(sesion.startedAt)}</p></div>
      <Boton onClick={() => abrir(<Describir sesion={sesion} pedir={pedir} />)}>Nombre y notas</Boton><Boton variante="principal" onClick={() => abrir(<Terminar sesion={sesion} alTerminar={() => salir(`/historial/${sesion.id}`)} />)}><Icono nombre="hecho" />Terminar</Boton></div>
    {sesion.reopenReason && <div className="panel aviso">Sesión reabierta: {sesion.reopenReason}</div>}
    <Cifras datos={[['Series', sesion.entries.reduce((n, e) => n + e.sets.length, 0)], ['Volumen', numero(sesion.volume, 0), UNIDADES[sesion.unit]]]} />
    {sesion.notes && <p>{sesion.notes}</p>}
    {sesion.entries.map((e, i) => <Ejercicio key={e.id} sesion={sesion} ejercicio={e} indice={i} pedir={pedir} refrescar={refrescar} abrir={abrir} />)}
    {sesion.entries.length === 0 && <Vacio icono="pesa"><p>Añade el primer ejercicio para empezar a anotar series.</p></Vacio>}
    <div className="fila">
      <Boton onClick={async () => { const ejercicios = await cliente.fetchQuery(consultas.ejercicios); abrir(<ElegirEjercicio ejercicios={ejercicios} alElegir={e => pedir('POST', '/ejercicios', { exerciseId: e.id })} />); }}><Icono nombre="mas" />Añadir ejercicio</Boton>
      {sesion.entries.length > 1 && <Boton onClick={() => abrir(<Agrupar sesion={sesion} pedir={pedir} />)}><Icono nombre="unir" />Hacer superserie</Boton>}
      <Boton variante="peligro" onClick={() => abrir(<Confirmar titulo="Cancelar el entrenamiento" texto="No contará para tu volumen ni tus récords, y no se podrá recuperar." boton="Cancelar el entrenamiento"
        enviar={async () => { await api('POST', ruta + '/cancelar', {}); await salir('/historial'); }} />)}>Cancelar entrenamiento</Boton>
    </div>
    {dialogo}
  </>;
}

function Ejercicio({ sesion, ejercicio: e, indice, pedir, refrescar, abrir }: { sesion: SessionView; ejercicio: EntryView; indice: number; pedir: Pedir; refrescar: (s: SessionView) => void; abrir: (dialogo: React.ReactNode) => void }) {
  const base = `/ejercicios/${e.id}`, nombre = `«${e.name}»`;
  const boton = (icono: NombreIcono, titulo: string, alPulsar: () => unknown, disabled = false) => <Boton variante="solo" aria-label={`${titulo} ${nombre}`} title={titulo} disabled={disabled} onClick={alPulsar}><Icono nombre={icono} /></Boton>;
  const quitar = () => pedir('DELETE', base);
  return <section className={clases('panel ejercicio', e.superset !== null && 'unido')}>
    <div className="relleno bloque">
      <div className="fila"><h2 className="crece"><Link to={`/ejercicios/${e.exerciseId}`}>{e.name}</Link></h2>{e.superset && <Etiqueta fuerte>Superserie {e.superset}</Etiqueta>}
        <div>{boton('subir', 'Subir', () => pedir('PUT', base + '/posicion', { position: indice }), indice === 0)}{boton('bajar', 'Bajar', () => pedir('PUT', base + '/posicion', { position: indice + 2 }), indice === sesion.entries.length - 1)}
          {e.superset && boton('separar', 'Sacar de la superserie', () => pedir('DELETE', base + '/superserie'))}{boton('editar', 'Notas de', () => abrir(<Anotar ejercicio={e} enviar={notes => pedir('PUT', base + '/notas', { notes })} />))}
          {boton('borrar', 'Quitar', e.sets.length === 0 ? quitar : () => abrir(<Confirmar titulo="Quitar ejercicio" texto={`Se borrarán las ${e.sets.length} series anotadas de ${nombre}.`} boton="Quitar" enviar={quitar} />))}</div></div>
      {e.target && <p className="suave">Objetivo: {objetivo(e.target)}</p>}
      {e.notes && <p>{e.notes}</p>}
      {e.suggestion && <p className="consejo"><strong>Hoy: {consejo(e.suggestion)}</strong>. {e.suggestion.reason}</p>}
      {e.last && <p className="suave pequeno">Última vez: {e.last.filter(s => s.type !== 'Warmup').map(medida).join(', ') || 'solo calentamiento'}</p>}
      {e.sets.length > 0 && <ListaSeries ejercicio={e} botones={s => <>{boton('editar', `Corregir la serie ${s.position} de`, () => abrir(<Corregir ejercicio={e} serie={s} pedir={pedir} />))}
        {boton('borrar', `Borrar la serie ${s.position} de`, () => pedir('DELETE', `${base}/series/${s.id}`))}</>} />}
    </div>
    <div className="relleno"><FormularioSerie sesion={sesion} ejercicio={e} ruta={`/sesiones/${sesion.id}${base}`} alAnotar={refrescar} /></div>
  </section>;
}

const Corregir = ({ ejercicio: e, serie: s, pedir }: { ejercicio: EntryView; serie: SetView; pedir: Pedir }) =>
  <Dialogo titulo={`Serie ${s.position} de ${e.name}`} boton="Guardar" enviar={datos => pedir('PUT', `/ejercicios/${e.id}/series/${s.id}`, leerSerie(datos))}>
    <CamposSerie carga={e.loadType} valores={{ peso: escrito(s.weight?.value), unidad: s.weight?.unit, reps: escrito(s.reps), tiempo: s.seconds ? tiempo(s.seconds) : '', esfuerzo: escrito(s.effort?.value), escala: s.effort?.scale, tipo: s.type }} />
    <Campo texto="Nota"><input name="notas" maxLength={300} defaultValue={s.notes ?? ''} /></Campo>
  </Dialogo>;

const Anotar = ({ ejercicio: e, enviar }: { ejercicio: EntryView; enviar: (notas: string | null) => unknown }) =>
  <Dialogo titulo={`Notas de ${e.name}`} boton="Guardar" enviar={datos => enviar(texto(datos, 'notas') || null)}><Campo texto="Notas"><textarea name="notas" maxLength={500} defaultValue={e.notes ?? ''} /></Campo></Dialogo>;

const Describir = ({ sesion: s, pedir }: { sesion: SessionView; pedir: Pedir }) =>
  <Dialogo titulo="Nombre y notas" boton="Guardar" enviar={datos => pedir('PUT', '', { name: texto(datos, 'nombre'), notes: texto(datos, 'notas') || null })}>
    <Campo texto="Nombre"><input name="nombre" required maxLength={100} defaultValue={s.name} /></Campo><Campo texto="Notas"><textarea name="notas" maxLength={2000} defaultValue={s.notes ?? ''} /></Campo>
  </Dialogo>;

const Agrupar = ({ sesion, pedir }: { sesion: SessionView; pedir: Pedir }) =>
  <Dialogo titulo="Hacer una superserie" boton="Agrupar" enviar={datos => pedir('POST', '/superseries', { entries: datos.getAll('ejercicio') })}>
    <p className="suave">Marca los ejercicios que haces seguidos, sin descansar entre ellos.</p>{sesion.entries.map(e => <Casilla key={e.id} name="ejercicio" value={e.id} texto={e.name} />)}
  </Dialogo>;

function Terminar({ sesion, alTerminar }: { sesion: SessionView; alTerminar: () => Promise<void> }) {
  const inicio = new Date(sesion.startedAt), pasado = Date.now() - inicio.getTime() > 6 * 36e5, propuesta = paraCampo(pasado ? new Date(inicio.getTime() + 36e5) : new Date());
  return <Dialogo titulo="Terminar el entrenamiento" boton="Terminar" enviar={async datos => {
    // Sin cambiar la hora propuesta se envía vacía: el campo pierde los segundos y podría quedar antes del inicio.
    const elegida = texto(datos, 'fin'), original = texto(datos, 'propuesta');
    await api('POST', `/sesiones/${sesion.id}/terminar`, { finishedAt: !pasado && elegida === original ? null : deCampo(elegida) });
    await alTerminar();
  }}>
    <input type="hidden" name="propuesta" defaultValue={propuesta} />
    <Campo texto="Hora de fin"><input type="datetime-local" name="fin" required defaultValue={propuesta} /></Campo><p className="suave pequeno">Los ejercicios sin series se quedan en la sesión, pero no cuentan.</p>
  </Dialogo>;
}

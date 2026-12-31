import { Boton, Campo, Casilla, Etiqueta, Icono, Lista, Tabla, Vacio, useDialogo } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router';
import type { Equipment, ExerciseDetails, ExerciseView, LoadType, MovementPattern, MuscleGroup } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api, consultas } from '../servidor';
import { CARGAS, EQUIPOS, MUSCULOS, PATRONES, sinTildes, texto } from '../textos';

export function Ejercicios() {
  const { data: todos, refetch } = useSuspenseQuery(consultas.todosLosEjercicios);
  const [dialogo, abrir] = useDialogo();
  const [buscado, setBuscado] = useState('');
  const [musculo, setMusculo] = useState('');
  const [origen, setOrigen] = useState('');
  const vistos = todos.filter(
    e =>
      sinTildes(e.name).includes(sinTildes(buscado.trim())) &&
      (!musculo || e.primaryMuscle === musculo || e.secondaryMuscles.some(m => m === musculo)) &&
      (origen === 'archivados' ? e.archived : !e.archived && (origen !== 'propios' || !e.global))
  );
  const editar = (e?: ExerciseView) => abrir(<Editar ejercicio={e} alGuardar={refetch} />);
  const cambiar = async (e: ExerciseView, orden: 'archivar' | 'recuperar') => {
    await api('POST', `/ejercicios/${e.id}/${orden}`, {});
    await refetch();
  };
  return (
    <>
      <div className="fila">
        <h1 className="crece titular">Ejercicios</h1>
        <Boton variante="principal" onClick={() => editar()}>
          <Icono nombre="mas" />
          Nuevo ejercicio
        </Boton>
      </div>
      <div className="fila">
        <div className="crece">
          <input
            type="search"
            placeholder="Buscar"
            aria-label="Buscar ejercicio"
            value={buscado}
            onChange={e => setBuscado(e.target.value)}
          />
        </div>
        <div className="crece corto">
          <Lista
            aria-label="Músculo"
            value={musculo}
            onChange={e => setMusculo(e.target.value)}
            opciones={{ '': 'Todos los músculos', ...MUSCULOS }}
          />
        </div>
        <div className="crece corto">
          <Lista
            aria-label="Origen"
            value={origen}
            onChange={e => setOrigen(e.target.value)}
            opciones={{ '': 'Catálogo y propios', propios: 'Solo los míos', archivados: 'Archivados' }}
          />
        </div>
      </div>
      <div>
        {vistos.length === 0 ? (
          <Vacio icono="pesa">
            <p>Ningún ejercicio coincide.</p>
          </Vacio>
        ) : (
          <Tabla movil="compacta" columnas={['Ejercicio', 'Músculos', 'Equipo', 'Movimiento', '']}>
            {vistos.map(e => (
              <tr key={e.id}>
                <td>
                  <Link to={`/ejercicios/${e.id}`}>{e.name}</Link>
                  {!e.global && (
                    <>
                      {' '}
                      <Etiqueta>Propio</Etiqueta>
                    </>
                  )}
                </td>
                <td>
                  {MUSCULOS[e.primaryMuscle]}
                  {e.secondaryMuscles.length > 0 && (
                    <div className="suave pequeno">{e.secondaryMuscles.map(m => MUSCULOS[m]).join(', ')}</div>
                  )}
                </td>
                <td>{EQUIPOS[e.equipment]}</td>
                <td>{PATRONES[e.pattern]}</td>
                <td className="acciones">
                  {!e.global &&
                    (e.archived ? (
                      <Boton variante="enlace" onClick={() => cambiar(e, 'recuperar')}>
                        Recuperar
                      </Boton>
                    ) : (
                      <>
                        <Boton variante="enlace" onClick={() => editar(e)}>
                          Editar
                        </Boton>
                        <Boton variante="enlace" onClick={() => cambiar(e, 'archivar')}>
                          Archivar
                        </Boton>
                      </>
                    ))}
                </td>
              </tr>
            ))}
          </Tabla>
        )}
      </div>
      {dialogo}
    </>
  );
}

function Editar({ ejercicio: e, alGuardar }: { ejercicio?: ExerciseView | undefined; alGuardar: () => Promise<unknown> }) {
  const guardar = async (datos: FormData) => {
    const detalles: ExerciseDetails = {
      name: texto(datos, 'nombre'),
      primaryMuscle: texto(datos, 'musculo') as MuscleGroup,
      secondaryMuscles: datos.getAll('secundario') as MuscleGroup[],
      equipment: texto(datos, 'equipo') as Equipment,
      pattern: texto(datos, 'patron') as MovementPattern,
      loadType: texto(datos, 'carga') as LoadType
    };
    await api(e ? 'PUT' : 'POST', '/ejercicios' + (e ? `/${e.id}` : ''), detalles);
    await alGuardar();
  };
  return (
    <Dialogo titulo={e ? 'Editar ejercicio' : 'Nuevo ejercicio'} boton="Guardar" enviar={guardar}>
      <Campo texto="Nombre">
        <input name="nombre" required maxLength={100} defaultValue={e?.name} />
      </Campo>
      <div className="campos">
        <Campo texto="Músculo principal">
          <Lista name="musculo" opciones={MUSCULOS} defaultValue={e?.primaryMuscle} />
        </Campo>
        <Campo texto="Equipo">
          <Lista name="equipo" opciones={EQUIPOS} defaultValue={e?.equipment} />
        </Campo>
        <Campo texto="Movimiento">
          <Lista name="patron" opciones={PATRONES} defaultValue={e?.pattern} />
        </Campo>
        <Campo texto="Cómo se mide">
          <Lista name="carga" opciones={CARGAS} defaultValue={e?.loadType} />
        </Campo>
      </div>
      <details open={(e?.secondaryMuscles.length ?? 0) > 0}>
        <summary>Músculos secundarios</summary>
        <div className="campos">
          {(Object.entries(MUSCULOS) as [MuscleGroup, string][]).map(([v, t]) => (
            <Casilla key={v} name="secundario" value={v} texto={t} defaultChecked={e?.secondaryMuscles.includes(v) ?? false} />
          ))}
        </div>
      </details>
    </Dialogo>
  );
}

import { Boton, Campo, Formulario, Icono, Lista, Vacio, useDialogo } from '@ofm24/ui';
import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { useRef, useState, type ComponentProps } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import type { LoadType, TemplateData, TemplateExerciseView, TemplateItemData } from '../api.gen';
import { api, consultas } from '../servidor';
import { leerTiempo, obligatorio, texto, tiempo } from '../textos';
import { ElegirEjercicio } from './ElegirEjercicio';

/** Un ejercicio de la rutina, con lo escrito en sus campos. */
export interface Fila {
  clave: number;
  id: string;
  nombre: string;
  carga: LoadType;
  superserie: string;
  series: string;
  minimo: string;
  maximo: string;
  tiempo: string;
  descanso: string;
}

const HABITUAL = { superserie: '', series: '3', minimo: '8', maximo: '12', tiempo: '1:00', descanso: '1:30' };
const deVista = (e: TemplateExerciseView, clave: number): Fila => ({
  clave,
  id: e.exerciseId,
  nombre: e.name,
  carga: e.loadType,
  superserie: String(e.superset ?? ''),
  series: String(e.target.sets),
  minimo: String(e.target.repMin ?? 8),
  maximo: String(e.target.repMax ?? 12),
  tiempo: e.target.holdSeconds ? tiempo(e.target.holdSeconds) : '1:00',
  descanso: tiempo(e.target.restSeconds)
});
export const aDatos = (f: Fila): TemplateItemData => ({
  exerciseId: f.id,
  superset: f.superserie ? Number(f.superserie) : null,
  target: {
    sets: Number(f.series),
    restSeconds: leerTiempo(f.descanso, 'El descanso') ?? 0,
    ...(f.carga === 'Time'
      ? { holdSeconds: obligatorio(leerTiempo(f.tiempo), 'el tiempo') }
      : { repMin: Number(f.minimo), repMax: Number(f.maximo) })
  }
});

export function Rutina() {
  const { id = 'nueva' } = useParams();
  const cliente = useQueryClient();
  const navegar = useNavigate();
  const [dialogo, abrir] = useDialogo();
  const { data: rutinas } = useSuspenseQuery(consultas.rutinas);
  const actual = id === 'nueva' ? null : rutinas.find(r => r.id === id);
  const [filas, setFilas] = useState<Fila[]>(() => actual?.exercises.map(deVista) ?? []);
  const siguiente = useRef(filas.length);
  if (actual === undefined) throw new Error('La rutina no existe.');

  const cambiar = (clave: number, cambio: Partial<Fila>) => setFilas(fs => fs.map(f => (f.clave === clave ? { ...f, ...cambio } : f)));
  const mover = (i: number, paso: number) =>
    setFilas(fs => {
      const otras = [...fs];
      const [f] = otras.splice(i, 1);
      otras.splice(i + paso, 0, f!);
      return otras;
    });
  const guardar = async (datos: FormData) => {
    const rutina: TemplateData = { name: texto(datos, 'nombre'), notes: texto(datos, 'notas') || null, exercises: filas.map(aDatos) };
    await api(actual ? 'PUT' : 'POST', '/rutinas' + (actual ? `/${id}` : ''), rutina);
    await cliente.invalidateQueries({ queryKey: consultas.rutinas.queryKey });
    await navegar('/rutinas');
  };
  const anadir = async () => {
    const ejercicios = await cliente.fetchQuery(consultas.ejercicios);
    abrir(
      <ElegirEjercicio
        ejercicios={ejercicios}
        alElegir={e => setFilas(fs => [...fs, { ...HABITUAL, clave: siguiente.current++, id: e.id, nombre: e.name, carga: e.loadType }])}
      />
    );
  };
  return (
    <>
      <Link to="/rutinas">Todas las rutinas</Link>
      <h1>{actual ? actual.name : 'Nueva rutina'}</h1>
      <Formulario
        enviar={guardar}
        pie={ocupado => (
          <div className="fila">
            <Boton onClick={anadir}>
              <Icono nombre="mas" />
              Añadir ejercicio
            </Boton>
            <Boton type="submit" variante="principal" disabled={ocupado}>
              Guardar rutina
            </Boton>
          </div>
        )}
      >
        <div className="panel relleno bloque">
          <Campo texto="Nombre">
            <input name="nombre" required maxLength={100} placeholder="Empuje" defaultValue={actual?.name} />
          </Campo>
          <Campo texto="Notas (opcional)">
            <input name="notas" maxLength={1000} defaultValue={actual?.notes ?? ''} />
          </Campo>
        </div>
        <div className="bloque">
          {filas.length === 0 && (
            <Vacio icono="pesa">
              <p>Añade los ejercicios en el orden en que los haces.</p>
            </Vacio>
          )}
          {filas.map((f, i) => {
            const entrada = (
              campo: 'series' | 'minimo' | 'maximo' | 'tiempo' | 'descanso',
              titulo: string,
              atributos?: ComponentProps<'input'>
            ) => (
              <Campo texto={titulo}>
                <input
                  required
                  autoComplete="off"
                  value={f[campo]}
                  onChange={e => cambiar(f.clave, { [campo]: e.target.value })}
                  {...atributos}
                />
              </Campo>
            );
            const entero = { inputMode: 'numeric', pattern: '[0-9]+' } as const;
            return (
              <section key={f.clave} className="panel relleno bloque">
                <div className="fila">
                  <h2 className="crece">{f.nombre}</h2>
                  <div>
                    <Boton variante="solo" aria-label={`Subir ${f.nombre}`} disabled={i === 0} onClick={() => mover(i, -1)}>
                      <Icono nombre="subir" />
                    </Boton>
                    <Boton variante="solo" aria-label={`Bajar ${f.nombre}`} disabled={i === filas.length - 1} onClick={() => mover(i, 1)}>
                      <Icono nombre="bajar" />
                    </Boton>
                    <Boton variante="solo" aria-label={`Quitar ${f.nombre}`} onClick={() => setFilas(fs => fs.filter(x => x !== f))}>
                      <Icono nombre="borrar" />
                    </Boton>
                  </div>
                </div>
                <div className="campos">
                  {entrada('series', 'Series', entero)}
                  {f.carga === 'Time' ? (
                    entrada('tiempo', 'Tiempo')
                  ) : (
                    <>
                      {entrada('minimo', 'Rep. mínimas', entero)}
                      {entrada('maximo', 'Rep. máximas', entero)}
                    </>
                  )}
                  {entrada('descanso', 'Descanso')}
                  <Campo texto="Superserie">
                    <Lista
                      value={f.superserie}
                      onChange={e => cambiar(f.clave, { superserie: e.target.value })}
                      opciones={[
                        ['', 'No'],
                        ['1', 'Grupo 1'],
                        ['2', 'Grupo 2'],
                        ['3', 'Grupo 3'],
                        ['4', 'Grupo 4']
                      ]}
                    />
                  </Campo>
                </div>
              </section>
            );
          })}
        </div>
      </Formulario>
      {dialogo}
    </>
  );
}

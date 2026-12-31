import { crearApi, type Metodo } from '@ofm24/ui';
import { QueryClient, queryOptions } from '@tanstack/react-query';
import type {
  ExerciseProgress,
  ExerciseView,
  LiftPaths,
  Overview,
  ProfileData,
  RecordBook,
  RunView,
  SessionView,
  StravaStatus,
  TemplateView,
  WeightUnit
} from './api.gen';

export interface Yo {
  name: string | null;
  preferredUnit: WeightUnit;
}

let conSesion = false;
export const sesionAbierta = (abierta: boolean) => {
  conSesion = abierta;
};

const pedir = crearApi({
  cabeceras: () => ({ 'X-Requested-With': 'panel' }),
  sinConexion: 'No hay conexión con el servidor. No se ha guardado.',
  mensajes: { 400: 'Revisa los datos: falta alguno o no es válido.' },
  // La sesión dura poco a propósito. Si caduca a mitad, el SSO suele renovarla sin preguntar y se vuelve a la misma página.
  alCaducar: () => {
    if (!conSesion) return;
    conSesion = false;
    sessionStorage.setItem('volver', location.hash);
    location.href = '/api/sso/entrar';
  }
});

let olvidar = () => {};

/** Tras escribir se olvida lo leído: una serie corregida cambia récords, historial y resumen. */
export async function api<T = void>(metodo: Metodo, ruta: string, cuerpo?: unknown, señal?: AbortSignal) {
  const respuesta = await pedir<T>(metodo, ruta, cuerpo, señal);
  if (metodo !== 'GET') olvidar();
  return respuesta;
}

/** Lo leído dura lo que la página: cada visita trae lo último. */
export function crearCliente() {
  const cliente = new QueryClient({ defaultOptions: { queries: { networkMode: 'always', retry: false, gcTime: 1000, staleTime: 1000 } } });
  olvidar = () => {
    cliente.removeQueries({ type: 'inactive' });
    void cliente.invalidateQueries({ refetchType: 'none' }); // Lo que está en pantalla lo renueva quien ha escrito.
  };
  return cliente;
}

const leer = <T>(...ruta: [string, ...string[]]) =>
  queryOptions({ queryKey: ruta, queryFn: ({ signal }) => api<T>('GET', '/' + ruta.join('/'), undefined, signal) });
export const consultas = {
  basicos: leer<LiftPaths>('basicos'),
  resumen: queryOptions({
    queryKey: ['resumen'],
    queryFn: () => api<Overview>('GET', '/resumen?zona=' + encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone))
  }),
  activa: leer<SessionView | null>('sesiones', 'activa'),
  sesion: (id: string) => leer<SessionView>('sesiones', id),
  rutinas: leer<TemplateView[]>('rutinas'),
  ejercicios: leer<ExerciseView[]>('ejercicios'),
  todosLosEjercicios: queryOptions({
    queryKey: ['ejercicios', 'todos'],
    queryFn: () => api<ExerciseView[]>('GET', '/ejercicios?archivados=true')
  }),
  evolucion: (id: string) => leer<ExerciseProgress>('ejercicios', id, 'evolucion'),
  records: leer<RecordBook>('records'),
  strava: leer<StravaStatus>('strava'),
  carrera: (id: string) => leer<RunView>('carreras', id),
  perfil: leer<ProfileData>('perfil')
};

const PAGINA = 20;
/** Lista que se pide por páginas con ?desde= y ?cuantas=. */
export const porPaginas = <T>(ruta: string) => ({
  queryKey: [ruta, 'paginas'],
  initialPageParam: 0,
  queryFn: ({ pageParam }: { pageParam: number }) => api<T[]>('GET', `/${ruta}?desde=${pageParam}&cuantas=${PAGINA}`),
  getNextPageParam: (ultima: T[], todas: T[][]) => (ultima.length < PAGINA ? undefined : todas.length * PAGINA)
});

import { Acceso, Avisos, Boton, Formulario, Icono, Vacio, mensajeDe } from '@ofm24/ui';
import { QueryClientProvider, useQueryErrorResetBoundary, type QueryClient } from '@tanstack/react-query';
import { Component, Suspense, useLayoutEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Link, NavLink, Outlet, createHashRouter, useLocation } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { Carrera } from './correr/Carrera';
import { Correr } from './correr/Correr';
import { Descanso, pararDescanso } from './gimnasio/Descanso';
import { Ejercicio } from './gimnasio/Ejercicio';
import { Ejercicios } from './gimnasio/Ejercicios';
import { Entrenar } from './gimnasio/Entrenar';
import { Historial } from './gimnasio/Historial';
import { Records } from './gimnasio/Records';
import { Rutina } from './gimnasio/Rutina';
import { Rutinas } from './gimnasio/Rutinas';
import { Sesion } from './gimnasio/Sesion';
import { Inicio } from './paginas/Inicio';
import { Mas } from './paginas/Mas';
import { Perfil } from './paginas/Perfil';
import { api, sesionAbierta, type Yo } from './servidor';
import { SesionActual, useYo } from './sesion';

const SECCIONES = [
  ['/', 'Inicio'],
  ['/entrenar', 'Entrenar'],
  ['/rutinas', 'Rutinas'],
  ['/ejercicios', 'Ejercicios'],
  ['/historial', 'Historial'],
  ['/correr', 'Correr'],
  ['/records', 'Récords']
] as const;
/** En el móvil no caben todas: abajo van las del día a día, y el resto en «Más». */
const ABAJO = [
  ['/', 'Inicio', 'casa'],
  ['/entrenar', 'Entrenar', 'pesa'],
  ['/correr', 'Correr', 'correr'],
  ['/historial', 'Historial', 'historial'],
  ['/mas', 'Más', 'puntos']
] as const;
const EN_MAS = ['/rutinas', '/ejercicios', '/records', '/perfil'];

class Frontera extends Component<{ alReintentar: () => void; children: ReactNode }, { error: unknown }> {
  state = { error: null as unknown };
  static getDerivedStateFromError = (error: unknown) => ({ error });
  render() {
    if (this.state.error === null) return this.props.children;
    return (
      <Vacio icono="pesa">
        <p>{mensajeDe(this.state.error)}</p>
        <Boton
          onClick={() => {
            this.props.alReintentar();
            this.setState({ error: null });
          }}
        >
          Reintentar
        </Boton>
      </Vacio>
    );
  }
}

function Marco({ alSalir }: { alSalir: () => void }) {
  const yo = useYo();
  const { pathname } = useLocation();
  const { reset } = useQueryErrorResetBoundary();
  const menu = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    scrollTo(0, 0);
    menu.current?.querySelector('[aria-current]')?.scrollIntoView({ block: 'nearest', inline: 'center' });
  }, [pathname]);
  const salir = async () => {
    await api('DELETE', '/sesion');
    alSalir();
  };
  return (
    <>
      <header className="cabecera">
        <Link className="marca" to="/">
          <img src="/icono.svg" alt="" />
          FitTrack
        </Link>
        <nav ref={menu} aria-label="Principal">
          {SECCIONES.map(([destino, texto]) => (
            <NavLink key={destino} to={destino} end={destino === '/'}>
              {texto}
            </NavLink>
          ))}
        </nav>
        <NavLink className="solo-grande" to="/perfil">
          {yo.name || 'Mi perfil'}
        </NavLink>
        <Boton variante="enlace" className="solo-grande" onClick={salir}>
          <Icono nombre="salir" />
          Salir
        </Boton>
      </header>
      {/* Al navegar se sigue viendo la página anterior hasta que la nueva tiene sus datos.
        La clave hace que la entrada se anime una vez por página. */}
      <Suspense
        fallback={
          <main>
            <p className="suave" role="status">
              Cargando…
            </p>
          </main>
        }
      >
        <main key={pathname} className="entra">
          <Frontera alReintentar={reset}>
            <Outlet context={salir} />
          </Frontera>
        </main>
      </Suspense>
      <nav className="abajo" aria-label="Secciones">
        {ABAJO.map(([destino, texto, icono]) => {
          const aqui =
            destino === '/' ? pathname === '/' : [destino, ...(destino === '/mas' ? EN_MAS : [])].some(d => pathname.startsWith(d));
          return (
            <Link key={destino} to={destino} aria-current={aqui ? 'page' : undefined}>
              <Icono nombre={icono} />
              {texto}
            </Link>
          );
        })}
      </nav>
    </>
  );
}

export function App({ cliente, inicial, mensaje }: { cliente: QueryClient; inicial: Yo | null; mensaje: string }) {
  const [yo, setYo] = useState(inicial);
  const router = useMemo(
    () =>
      createHashRouter([
        {
          element: (
            <Marco
              alSalir={() => {
                sesionAbierta(false);
                pararDescanso();
                cliente.clear();
                setYo(null);
              }}
            />
          ),
          children: [
            { path: '/entrenar', element: <Entrenar /> },
            { path: '/rutinas', element: <Rutinas /> },
            { path: '/rutinas/:id', element: <Rutina /> },
            { path: '/ejercicios', element: <Ejercicios /> },
            { path: '/ejercicios/:id', element: <Ejercicio /> },
            { path: '/historial', element: <Historial /> },
            { path: '/historial/:id', element: <Sesion /> },
            { path: '/correr', element: <Correr /> },
            { path: '/correr/:id', element: <Carrera /> },
            { path: '/records', element: <Records /> },
            { path: '/mas', element: <Mas /> },
            { path: '/perfil', element: <Perfil alCambiar={preferredUnit => setYo(y => y && { ...y, preferredUnit })} /> },
            { path: '*', element: <Inicio /> }
          ]
        }
      ]),
    [cliente]
  );
  return (
    <QueryClientProvider client={cliente}>
      {yo ? (
        <SesionActual value={yo}>
          <RouterProvider router={router} />
          <Descanso />
        </SesionActual>
      ) : (
        <Acceso titulo="FitTrack" lema="Tu gimnasio y tus carreras, serie a serie y kilómetro a kilómetro.">
          <Formulario
            mensaje={mensaje}
            enviar={() => {
              location.href = '/api/sso/entrar';
            }}
            pie={ocupado => (
              <Boton type="submit" variante="principal" disabled={ocupado}>
                Entrar con el SSO
              </Boton>
            )}
          />
        </Acceso>
      )}
      <Avisos />
    </QueryClientProvider>
  );
}

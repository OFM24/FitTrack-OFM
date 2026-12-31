import { avisar } from '@ofm24/ui';
import { createContext, useContext } from 'react';
import type { Yo } from './servidor';

const ACCESO: Record<string, string> = {
  'sin-permiso': 'Tu usuario no tiene acceso a FitTrack. Pide a tu administrador del SSO que te lo asigne.',
  error: 'No se ha podido entrar con el SSO. Prueba otra vez.'
};
const STRAVA: Record<string, [texto: string, error: boolean]> = {
  'strava-conectado': ['Strava conectado.', false],
  'strava-cancelado': ['No se ha conectado Strava.', false],
  'strava-error': ['No se ha podido conectar con Strava. Prueba otra vez.', true],
  'strava-sin-permiso': ['Strava no ha dado permiso para leer tus actividades. Conéctala de nuevo y deja marcada esa casilla.', true]
};

/**
 * El SSO y Strava devuelven al navegador a una dirección con el resultado. Se cuenta una vez y se limpia, para que recargar no lo repita.
 * Devuelve el mensaje que debe salir en el acceso.
 */
export function atenderVuelta(conSesion: boolean): string {
  const [, seccion, resultado = ''] = location.hash.split('/');
  const guardada = sessionStorage.getItem('volver');
  if (seccion === 'acceso') {
    sessionStorage.removeItem('volver');
    history.replaceState(null, '', location.pathname);
    const mensaje = ACCESO[resultado] ?? ACCESO.error!;
    if (!conSesion) return mensaje;
    avisar(mensaje, true);
  } else if (conSesion) {
    sessionStorage.removeItem('volver');
    if (guardada) history.replaceState(null, '', guardada);
    const strava = seccion === 'correr' ? STRAVA[resultado] : undefined;
    if (strava) {
      history.replaceState(null, '', '#/correr');
      avisar(...strava);
    }
  }
  return '';
}

export const SesionActual = createContext<Yo | null>(null);
export const useYo = () => {
  const yo = useContext(SesionActual);
  if (!yo) throw new Error('No hay sesión.');
  return yo;
};

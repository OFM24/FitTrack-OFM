import { numero } from '@ofm24/ui';
import type { SyncResult } from '../api.gen';
import { tiempo } from '../textos';

export const ritmo = (segundos: number) => `${tiempo(segundos)} /km`;
export const km = (metros: number) => numero(metros / 1000, 2);
/** Kilómetros escritos, a metros con un decimal. */
export const aMetros = (kilometros: number) => Math.round(kilometros * 10000) / 10;

export function resumenStrava(r: SyncResult) {
  const partes = [
    r.imported && `${r.imported} nueva${r.imported === 1 ? '' : 's'}`,
    r.updated && `${r.updated} actualizada${r.updated === 1 ? '' : 's'}`,
    r.skipped && `${r.skipped} sin datos válidos`
  ].filter(Boolean);
  return (
    (partes.length ? `Strava: ${partes.join(', ')}.` : 'Strava: todo al día.') +
    (r.rateLimited ? ' Strava ha limitado las peticiones: el resto llegará en la próxima.' : '')
  );
}

import type { EntryView, SessionView } from '../api.gen';

/** Series que cuentan para el objetivo: ni calentamiento ni aproximación. */
export const hechas = (e: EntryView) => e.sets.filter(s => s.type !== 'Warmup' && s.type !== 'Approach').length;
export const completo = (e: EntryView) => e.target !== null && hechas(e) >= e.target.sets;
export const progreso = (e: EntryView) =>
  e.target ? `${hechas(e)} de ${e.target.sets}` : `${e.sets.length} ${e.sets.length === 1 ? 'serie' : 'series'}`;

/** Por dónde seguir: lo primero sin terminar a partir de ahí y, si no queda nada, lo de antes. */
export function pendiente(sesion: SessionView, desde = -1): EntryView | undefined {
  const { entries } = sesion;
  return [...entries.slice(desde + 1), ...entries.slice(0, Math.max(desde, 0))].find(e => !completo(e));
}

/** Tras anotar una serie: en una superserie toca el siguiente del grupo; si no, se sigue con el mismo. */
export function trasAnotar(sesion: SessionView, e: EntryView): string {
  const grupo = sesion.entries.filter(x => x.superset !== null && x.superset === e.superset);
  return grupo.length < 2 ? e.id : grupo[(grupo.findIndex(x => x.id === e.id) + 1) % grupo.length]!.id;
}

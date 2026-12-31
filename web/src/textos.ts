// Nombres, números y fechas. Los nombres cubren cada valor del contrato: si la API añade uno, esto deja de compilar.
import { numero } from '@ofm24/ui';
import type {
  EffortView,
  Equipment,
  LoadType,
  MovementPattern,
  MuscleGroup,
  RecordKind,
  RecordView,
  RunType,
  SetType,
  SetView,
  SuggestionView,
  WeightUnit,
  WeightView
} from './api.gen';

export const UNIDADES: Record<WeightUnit, string> = { Kg: 'kg', Lb: 'lb' };
export const MUSCULOS: Record<MuscleGroup, string> = {
  Chest: 'Pecho',
  Back: 'Espalda',
  Shoulders: 'Hombros',
  Biceps: 'Bíceps',
  Triceps: 'Tríceps',
  Forearms: 'Antebrazos',
  Quadriceps: 'Cuádriceps',
  Hamstrings: 'Isquiotibiales',
  Glutes: 'Glúteos',
  Calves: 'Gemelos',
  Adductors: 'Aductores',
  Core: 'Core',
  Traps: 'Trapecio',
  LowerBack: 'Lumbares'
};
export const EQUIPOS: Record<Equipment, string> = {
  Barbell: 'Barra',
  EzBar: 'Barra Z',
  TrapBar: 'Barra hexagonal',
  Dumbbell: 'Mancuernas',
  Kettlebell: 'Kettlebell',
  Machine: 'Máquina',
  Cable: 'Polea',
  Bodyweight: 'Peso corporal',
  Other: 'Otro'
};
export const PATRONES: Record<MovementPattern, string> = {
  HorizontalPush: 'Empuje horizontal',
  VerticalPush: 'Empuje vertical',
  HorizontalPull: 'Tirón horizontal',
  VerticalPull: 'Tirón vertical',
  Squat: 'Sentadilla',
  Hinge: 'Bisagra de cadera',
  Lunge: 'Zancada',
  Core: 'Core',
  Isolation: 'Aislamiento',
  Carry: 'Transporte'
};
export const CARGAS: Record<LoadType, string> = {
  Barbell: 'Barra',
  Dumbbell: 'Mancuerna',
  Machine: 'Máquina o polea',
  Bodyweight: 'Peso corporal, con o sin lastre',
  Time: 'Tiempo'
};
export const SERIES: Record<SetType, string> = {
  Working: 'Efectiva',
  Warmup: 'Calentamiento',
  Approach: 'Aproximación',
  DropSet: 'Drop set',
  Failure: 'Al fallo'
};
export const CARRERAS: Record<RunType, string> = { Easy: 'Rodaje', Intervals: 'Series', LongRun: 'Tirada larga', Race: 'Carrera' };
export const RECORDS: Record<RecordKind, string> = {
  MaxWeight: 'Peso máximo',
  EstimatedOneRepMax: '1RM estimado',
  BestSetVolume: 'Volumen en una serie',
  MostReps: 'Más repeticiones',
  LongestHold: 'Más tiempo',
  Fastest1K: '1 km',
  Fastest5K: '5 km',
  Fastest10K: '10 km',
  FastestHalfMarathon: 'Media maratón'
};

export const fecha = (cuando: string) =>
  new Date(cuando).toLocaleDateString('es', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' });
export const hora = (cuando: string) => new Date(cuando).toLocaleTimeString('es', { timeStyle: 'short' });

/** 3725 → 1:02:05 */
export function tiempo(segundos: number) {
  const s = Math.round(segundos);
  const dos = (n: number) => String(n).padStart(2, '0');
  return s >= 3600 ? `${Math.floor(s / 3600)}:${dos(Math.floor(s / 60) % 60)}:${dos(s % 60)}` : `${Math.floor(s / 60)}:${dos(s % 60)}`;
}

/** Un campo de texto de un formulario, sin espacios alrededor. */
export const texto = (datos: FormData, nombre: string) => String(datos.get(nombre) ?? '').trim();

/** 45:30, 1:02:05 o, si no lleva dos puntos, segundos. Vacío: null. */
export function leerTiempo(escrito: string, nombre = 'El tiempo') {
  const limpio = escrito.trim();
  if (!limpio) return null;
  if (!/^\d+(:[0-5]?\d){0,2}$/.test(limpio)) throw new Error(`${nombre} se escribe como 45:30 o 1:02:05.`);
  return limpio.split(':').reduce((total, parte) => total * 60 + Number(parte), 0);
}

/** Admite coma o punto decimal. Vacío: null. */
export function leerNumero(escrito: string, nombre = 'El valor') {
  const limpio = escrito.trim().replace(',', '.');
  if (!limpio) return null;
  if (!/^\d+(\.\d+)?$/.test(limpio)) throw new Error(`${nombre} debe ser un número.`);
  return Number(limpio);
}

/** Para los datos que el formulario ya exige: si faltan, lo dice. */
export function obligatorio<T>(valor: T | null, nombre: string): T {
  if (valor === null) throw new Error(`Falta ${nombre}.`);
  return valor;
}

/** Un número tal como se escribe en un campo. */
export const escrito = (valor: number | null | undefined) => (valor === null || valor === undefined ? '' : String(valor).replace('.', ','));
/** Fecha en hora local, como la pide un campo datetime-local. */
export const paraCampo = (f: Date) => new Date(f.getTime() - f.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
export const deCampo = (escrito: string) => new Date(escrito).toISOString();

export const peso = (p: WeightView) => `${numero(p.value, 2)} ${UNIDADES[p.unit]}`;
export const esfuerzo = (e: EffortView) => `${e.scale === 'Rir' ? 'RIR' : 'RPE'} ${numero(e.value)}`;
export function medida(s: Pick<SetView, 'seconds' | 'weight' | 'reps'>) {
  const carga = s.weight && s.weight.value > 0 ? peso(s.weight) : null;
  if (s.seconds) return tiempo(s.seconds) + (carga ? ` con ${carga}` : '');
  return carga ? `${carga} × ${s.reps}` : `${s.reps} rep.`;
}
export const consejo = (s: SuggestionView) =>
  s.holdSeconds ? tiempo(s.holdSeconds) : `${s.weight && s.weight.value > 0 ? peso(s.weight) + ' × ' : ''}${s.reps}`;

const EN_TIEMPO: readonly RecordKind[] = ['LongestHold', 'Fastest1K', 'Fastest5K', 'Fastest10K', 'FastestHalfMarathon'];
export function valorRecord(r: RecordView, valor = r.value) {
  if (EN_TIEMPO.includes(r.kind)) return tiempo(valor);
  if (r.kind === 'MostReps') return `${valor} rep.`;
  return `${numero(valor)} ${r.unit ? UNIDADES[r.unit] : ''}`;
}
export const nombreRecord = (r: RecordView) =>
  r.exerciseName ? `${r.exerciseName}: ${RECORDS[r.kind].toLowerCase().replace('1rm', '1RM')}` : RECORDS[r.kind];
export const sinTildes = (t: string) => t.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

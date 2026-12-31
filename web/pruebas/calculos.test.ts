import { expect, test } from 'vitest';
import type { RecordView } from '../src/api.gen';
import { ejemplo, enX, marcas, preparar, repartir, trazar } from '../src/camino/trazado';
import { leerMedidas } from '../src/correr/EditarCarrera';
import { resumenStrava } from '../src/correr/textos';
import { aDatos, type Fila } from '../src/gimnasio/Rutina';
import { duracion } from '../src/gimnasio/Sesion';
import { leerZonas } from '../src/paginas/Perfil';
import { deCampo, leerNumero, leerTiempo, medida, nombreRecord, paraCampo, tiempo, valorRecord } from '../src/textos';

const formulario = (pares: [string, string][]) => {
  const f = new FormData();
  pares.forEach(([k, v]) => f.append(k, v));
  return f;
};

test('los tiempos y los números se leen como se escriben', () => {
  expect([tiempo(59), tiempo(600), tiempo(3725)]).toEqual(['0:59', '10:00', '1:02:05']);
  expect([leerTiempo('45:30'), leerTiempo('1:02:05'), leerTiempo('90'), leerTiempo(' ')]).toEqual([2730, 3725, 90, null]);
  expect(() => leerTiempo('5:75')).toThrow('45:30');
  expect([leerNumero('82,5'), leerNumero('82.5'), leerNumero('')]).toEqual([82.5, 82.5, null]);
  expect(() => leerNumero('ocho', 'El peso')).toThrow('El peso debe ser un número.');
  const ahora = new Date('2026-07-01T10:20:00Z');
  expect(deCampo(paraCampo(ahora))).toBe(ahora.toISOString());
});

test('las series y las marcas se escriben según lo que miden', () => {
  expect(medida({ seconds: null, weight: { value: 82.5, unit: 'Kg' }, reps: 5 })).toBe('82,5 kg × 5');
  expect(medida({ seconds: null, weight: { value: 0, unit: 'Kg' }, reps: 12 })).toBe('12 rep.');
  expect(medida({ seconds: 60, weight: { value: 10, unit: 'Kg' }, reps: null })).toBe('1:00 con 10 kg');
  const r = { kind: 'EstimatedOneRepMax', exerciseName: 'Banca', value: 100.04, unit: 'Kg' } as RecordView;
  expect([nombreRecord(r), valorRecord(r)]).toEqual(['Banca: 1RM estimado', '100 kg']);
  expect(valorRecord({ ...r, kind: 'Fastest5K', value: 1500 })).toBe('25:00');
  expect([duracion('2026-01-01T10:00:00Z', '2026-01-01T10:00:20Z'), duracion('2026-01-01T10:00:00Z', '2026-01-01T11:05:00Z')]).toEqual([
    'menos de 1 min',
    '1 h 5 min'
  ]);
});

test('una rutina guarda repeticiones o tiempo, no las dos cosas', () => {
  const f: Fila = {
    clave: 0,
    id: 'x',
    nombre: 'Plancha',
    carga: 'Time',
    superserie: '2',
    series: '3',
    minimo: '8',
    maximo: '12',
    tiempo: '1:30',
    descanso: ''
  };
  expect(aDatos(f)).toEqual({ exerciseId: 'x', superset: 2, target: { sets: 3, restSeconds: 0, holdSeconds: 90 } });
  expect(aDatos({ ...f, carga: 'Barbell', superserie: '', descanso: '2:00' })).toEqual({
    exerciseId: 'x',
    superset: null,
    target: { sets: 3, restSeconds: 120, repMin: 8, repMax: 12 }
  });
});

test('las zonas van completas o vacías', () => {
  const leer = (vs: string[]) => leerZonas(formulario(vs.map(v => ['fc', v])), 'fc', 'pulsaciones', leerNumero);
  expect(leer(['', '', '', ''])).toBeNull();
  expect(leer(['120', '140', '160', '175'])).toEqual([120, 140, 160, 175]);
  expect(() => leer(['120', '', '160', '175'])).toThrow('Rellena los cuatro límites de pulsaciones');
});

test('una carrera lleva sus parciales en metros', () => {
  const m = leerMedidas(
    formulario([
      ['inicio', '2026-01-01T10:00'],
      ['km', '10,55'],
      ['tiempo', '52:10'],
      ['desnivel', ''],
      ['media', '150'],
      ['maxima', ''],
      ['pkm', '1'],
      ['ptiempo', '5:00'],
      ['pkm', '0,4'],
      ['ptiempo', '2:00']
    ])
  );
  expect(m).toMatchObject({
    meters: 10550,
    seconds: 3130,
    elevationGain: null,
    averageHeartRate: 150,
    maxHeartRate: null,
    splits: [
      { meters: 1000, seconds: 300 },
      { meters: 400, seconds: 120 }
    ]
  });
  expect(resumenStrava({ imported: 1, updated: 2, skipped: 0, rateLimited: false })).toBe('Strava: 1 nueva, 2 actualizadas.');
  expect(resumenStrava({ imported: 0, updated: 0, skipped: 0, rateLimited: false })).toBe('Strava: todo al día.');
});

test('el camino pasa por cada sesión y no inventa pesos entre ellas', () => {
  const puntos = [
    { x: 0, y: 100 },
    { x: 50, y: 60 },
    { x: 80, y: 60 },
    { x: 120, y: 90 }
  ];
  const muestras = trazar(puntos);
  for (const p of puntos) expect(enX(muestras, p.x).y).toBeCloseTo(p.y);
  expect(Math.min(...muestras.map(m => m.y))).toBeCloseTo(60);
  expect(Math.max(...muestras.map(m => m.y))).toBeCloseTo(100);
  expect(muestras.every((m, i) => i === 0 || m.s >= muestras[i - 1]!.s)).toBe(true);
  expect(enX(muestras, 500)).toBe(muestras.at(-1));
  expect(trazar([{ x: 5, y: 5 }])).toEqual([{ x: 5, y: 5, s: 0 }]);
});

test('dos sesiones del mismo día se quedan en la de más peso', () => {
  const [l] = preparar({
    unit: 'Kg',
    lifts: [
      {
        exerciseId: 'x',
        name: 'Press de banca con barra',
        points: [
          { date: '2026-01-01T09:00:00Z', weight: 90, isRecord: true },
          { date: '2026-01-01T12:00:00Z', weight: 80, isRecord: false },
          { date: '2026-01-05T09:00:00Z', weight: 85, isRecord: false }
        ]
      }
    ]
  });
  expect(l).toMatchObject({
    nombre: 'Banca',
    puntos: [
      { kilos: 90, record: true },
      { kilos: 85, record: false }
    ]
  });
  expect(preparar(ejemplo()).every(x => x.puntos.length === 14)).toBe(true);
});

test('las marcas cubren el rango y los nombres no se pisan', () => {
  const m = marcas(42.5, 142.5);
  expect(m[0]).toBeLessThanOrEqual(42.5);
  expect(m.at(-1)).toBeGreaterThanOrEqual(142.5);
  expect(marcas(60, 60).length).toBeGreaterThan(1);
  const sitios = repartir([100, 102, 40, 198], 19, 18, 200).toSorted((a, b) => a - b);
  sitios.slice(1).forEach((s, i) => expect(s - sitios[i]!).toBeGreaterThanOrEqual(19));
  expect(sitios.at(-1)).toBeLessThanOrEqual(200);
});

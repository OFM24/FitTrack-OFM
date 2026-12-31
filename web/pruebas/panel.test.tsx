import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, expect, test, vi } from 'vitest';
import { App } from '../src/App';
import type { EntryView, SessionView, SetRequest } from '../src/api.gen';
import { olvidarBorradores } from '../src/gimnasio/FormularioSerie';
import { api, crearCliente, sesionAbierta } from '../src/servidor';
import { pendiente, progreso, trasAnotar } from '../src/gimnasio/progreso';
import { atenderVuelta } from '../src/sesion';

const entrada = (id: string, name: string, mas: Partial<EntryView> = {}): EntryView => ({
  id,
  exerciseId: 'x' + id,
  name,
  primaryMuscle: 'Chest',
  loadType: 'Barbell',
  position: 1,
  superset: null,
  target: null,
  notes: null,
  volume: 0,
  sets: [],
  last: null,
  suggestion: { advice: 'IncreaseWeight', weight: { value: 82.5, unit: 'Kg' }, reps: 8, holdSeconds: null, reason: 'Llegaste a 12.' },
  ...mas
});
let sesion: SessionView;
let peticiones: { metodo: string; ruta: string; cuerpo: unknown }[];
let fallo: string | null;
let caducada: boolean;

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  olvidarBorradores();
  [peticiones, fallo, caducada] = [[], null, false];
  sesion = {
    id: 's',
    name: 'Empuje',
    startedAt: new Date().toISOString(),
    finishedAt: null,
    status: 'InProgress',
    notes: null,
    reopenReason: null,
    unit: 'Kg',
    volume: 0,
    muscles: [],
    entries: [entrada('a', 'Banca')],
    records: []
  };
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string, { method, body }: RequestInit) => {
      const ruta = url.replace('/api', '');
      const cuerpo = body ? JSON.parse(String(body)) : undefined;
      const json = (v: unknown, status = 200) =>
        new Response(JSON.stringify(v), { status, headers: { 'content-type': 'application/json' } });
      peticiones.push({ metodo: method!, ruta, cuerpo });
      if (caducada) return json({}, 401);
      if (fallo) return json({ detail: fallo }, 400);
      const serie = /\/sesiones\/s\/ejercicios\/(\w+)\/series$/.exec(ruta)?.[1];
      if (serie) {
        const s = cuerpo as SetRequest;
        sesion = {
          ...sesion,
          entries: sesion.entries.map(e =>
            e.id !== serie
              ? e
              : {
                  ...e,
                  sets: [
                    ...e.sets,
                    {
                      id: `n${e.sets.length}`,
                      position: e.sets.length + 1,
                      type: s.type,
                      weight: s.weight ?? null,
                      reps: s.reps ?? null,
                      seconds: null,
                      effort: null,
                      notes: null
                    }
                  ]
                }
          )
        };
      }
      if (ruta === '/ejercicios?archivados=true') return json([]);
      return json(sesion);
    })
  );
});

function abrir(hash: string) {
  location.hash = hash;
  sesionAbierta(true);
  return render(<App cliente={crearCliente()} inicial={{ name: 'Ana', preferredUnit: 'Kg' }} mensaje="" />);
}

test('propone la serie de hoy, la anota y vuelve a proponer lo mismo', async () => {
  abrir('#/entrenar');
  const form = await screen.findByRole('form', { name: 'Nueva serie de Banca' });
  const campo = (n: string) => within(form).getByLabelText<HTMLInputElement>(n);
  expect([campo('Peso').value, campo('Repeticiones').value]).toEqual(['82,5', '8']);
  await userEvent.clear(campo('Repeticiones'));
  await userEvent.type(campo('Repeticiones'), '7');
  const boton = within(form).getByRole('button', { name: 'Anotar serie' });
  await userEvent.click(boton);
  expect(await screen.findByText('82,5 kg × 7')).toBeTruthy();
  expect(peticiones.at(-1)).toMatchObject({
    metodo: 'POST',
    cuerpo: { type: 'Working', weight: { value: 82.5, unit: 'Kg' }, reps: 7, seconds: null, effort: null }
  });
  expect(campo('Repeticiones').value).toBe('7');
  await waitFor(() => expect(document.activeElement).toBe(boton));
  expect(screen.getByRole('timer').textContent).toBe('1:30');
});

test('si no se puede anotar, no se pierde lo escrito', async () => {
  abrir('#/entrenar');
  const reps = await screen.findByLabelText<HTMLInputElement>('Repeticiones');
  await userEvent.clear(reps);
  await userEvent.type(reps, '5');
  fallo = 'La sesión ya ha terminado.';
  await userEvent.click(screen.getByText('Anotar serie'));
  expect(await screen.findByText('La sesión ya ha terminado.')).toBeTruthy();
  expect(reps.value).toBe('5');
});

test('en una superserie se descansa al acabar la ronda', async () => {
  sesion.entries = [
    entrada('a', 'Banca', { superset: 1 }),
    entrada('b', 'Remo', { superset: 1, target: { sets: 3, repMin: 8, repMax: 12, holdSeconds: null, restSeconds: 60 } })
  ];
  abrir('#/entrenar');
  const anotar = async (n: string) =>
    userEvent.click(within(await screen.findByRole('form', { name: 'Nueva serie de ' + n })).getByRole('button'));
  await userEvent.click(await screen.findByText('Quitar').catch(() => document.body));
  await anotar('Banca');
  await waitFor(() => expect(sesion.entries[0]!.sets).toHaveLength(1));
  expect(screen.queryByRole('timer')).toBeNull();
  await anotar('Remo');
  expect((await screen.findByRole('timer')).textContent).toBe('1:00');
});

test('después de escribir no se enseñan datos de antes', async () => {
  sesion = { ...sesion, status: 'Completed', finishedAt: new Date().toISOString(), notes: 'Primera nota' };
  abrir('#/historial/s');
  await screen.findByText('Primera nota');
  await act(async () => {
    location.hash = '#/ejercicios';
  });
  await screen.findByRole('heading', { name: 'Ejercicios' });
  sesion = { ...sesion, notes: 'Nota corregida' };
  await api('PUT', '/sesiones/s', {});
  await act(async () => {
    location.hash = '#/historial/s';
  });
  expect(await screen.findByText('Nota corregida')).toBeTruthy();
});

test('un fallo al cargar deja reintentar', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => {});
  fallo = 'La base de datos no responde.';
  abrir('#/entrenar');
  expect(await screen.findByText('La base de datos no responde.')).toBeTruthy();
  fallo = null;
  await userEvent.click(screen.getByText('Reintentar'));
  expect(await screen.findByRole('heading', { name: 'Empuje' })).toBeTruthy();
});

test('al salir se ofrece entrar otra vez', async () => {
  abrir('#/entrenar');
  await userEvent.click(await screen.findByRole('button', { name: 'Salir' }));
  expect(await screen.findByText('Entrar con el SSO')).toBeTruthy();
  expect(peticiones.at(-1)).toMatchObject({ metodo: 'DELETE', ruta: '/sesion' });
});

test('si la sesión caduca, se recuerda la página para volver a ella', async () => {
  vi.spyOn(console, 'error').mockImplementation(() => {});
  caducada = true;
  abrir('#/ejercicios');
  await waitFor(() => expect(sessionStorage.getItem('volver')).toBe('#/ejercicios'));
  await act(async () => {
    history.replaceState(null, '', '/');
  });
  expect(atenderVuelta(true)).toBe('');
  expect(location.hash).toBe('#/ejercicios');
  expect(sessionStorage.getItem('volver')).toBeNull();
});

test('las vueltas del SSO y de Strava se cuentan una vez', () => {
  history.replaceState(null, '', '#/acceso/sin-permiso');
  expect(atenderVuelta(false)).toContain('no tiene acceso a FitTrack');
  expect(location.hash).toBe('');
  history.replaceState(null, '', '#/correr/strava-conectado');
  atenderVuelta(true);
  expect(location.hash).toBe('#/correr');
});

test('se sigue por lo primero sin terminar, y en superserie por el siguiente del grupo', () => {
  const target = { sets: 1, repMin: 8, repMax: 12, holdSeconds: null, restSeconds: 60 };
  const serie = (type: 'Working' | 'Warmup') => ({
    id: type,
    position: 1,
    type,
    weight: null,
    reps: 8,
    seconds: null,
    effort: null,
    notes: null
  });
  const a = entrada('a', 'Banca', { target, sets: [serie('Working')] });
  const b = entrada('b', 'Remo', { target, sets: [serie('Warmup')], superset: 1 });
  const c = entrada('c', 'Curl', { superset: 1 });
  const s = { ...sesion, entries: [a, b, c] };
  expect([progreso(a), progreso(b), progreso(c)]).toEqual(['1 de 1', '0 de 1', '0 series']);
  expect(pendiente(s)?.id).toBe('b');
  expect(pendiente(s, 1)?.id).toBe('c');
  expect([trasAnotar(s, a), trasAnotar(s, b), trasAnotar(s, c)]).toEqual(['a', 'c', 'b']);
});

test('en el móvil se anota con el pulgar y al completar propone el siguiente', async () => {
  vi.stubGlobal('matchMedia', (media: string) => ({ matches: true, media }));
  const target = { sets: 1, repMin: 8, repMax: 12, holdSeconds: null, restSeconds: 60 };
  sesion.entries = [entrada('a', 'Banca', { target }), entrada('b', 'Remo', { target })];
  abrir('#/entrenar');
  await userEvent.click(await screen.findByLabelText('Subir Peso'));
  await userEvent.click(screen.getByLabelText('Bajar Repeticiones'));
  await userEvent.click(screen.getByText('Anotar serie 1'));
  expect(await screen.findByLabelText('Corregir la serie 1: 85 kg × 7')).toBeTruthy();
  expect(peticiones.at(-1)).toMatchObject({ cuerpo: { type: 'Working', weight: { value: 85, unit: 'Kg' }, reps: 7 } });
  await userEvent.click(screen.getByText('Siguiente: Remo'));
  expect(await screen.findByRole('heading', { name: 'Remo' })).toBeTruthy();
  expect(screen.getByLabelText<HTMLInputElement>('Peso').value).toBe('82,5');
  vi.unstubAllGlobals();
});

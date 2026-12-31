import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { LiftPaths } from '../src/api.gen';

const dia = (n: number) => new Date(2026, 0, n, 12).toISOString();
const punto = (n: number, weight: number, isRecord: boolean) => ({ date: dia(n), weight, isRecord });
const datos: LiftPaths = {
  unit: 'Kg',
  lifts: [
    {
      exerciseId: 'b',
      name: 'Press de banca con barra',
      points: [punto(1, 60, true), punto(11, 70, true), punto(21, 65, false), punto(31, 80, true)]
    },
    { exerciseId: 's', name: 'Sentadilla trasera con barra', points: [punto(11, 90, true), punto(31, 100, true)] }
  ]
};

let cuadros: Map<number, FrameRequestCallback>;
let siguiente: number;
let ondas: number;
/** Deja pasar un fotograma en ese milisegundo. */
const cuadro = (ms: number) =>
  act(() => {
    const pendientes = [...cuadros.values()];
    cuadros.clear();
    pendientes.forEach(c => c(ms));
  });

beforeEach(() => {
  [cuadros, siguiente, ondas] = [new Map(), 0, 0];
  vi.resetModules(); // Que ya se haya visto se recuerda en el módulo.
  vi.stubGlobal('requestAnimationFrame', (c: FrameRequestCallback) => {
    cuadros.set(++siguiente, c);
    return siguiente;
  });
  vi.stubGlobal('cancelAnimationFrame', (n: number) => {
    cuadros.delete(n);
  });
  vi.stubGlobal('matchMedia', (media: string) => ({ matches: false, media }));
  Object.defineProperties(SVGElement.prototype, {
    clientWidth: { configurable: true, get: () => 640 },
    clientHeight: { configurable: true, get: () => 300 },
    animate: {
      configurable: true,
      value: () => {
        ondas++;
        return { finished: new Promise(() => {}) };
      }
    }
  });
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  for (const p of ['clientWidth', 'clientHeight', 'animate']) Reflect.deleteProperty(SVGElement.prototype, p);
});

async function pintar(d = datos) {
  const { Camino } = await import('../src/camino/Camino');
  const { container, unmount } = render(<Camino datos={d} />);
  const lienzo = screen.getByRole('img');
  return {
    unmount,
    lienzo,
    html: () => container.innerHTML,
    cifras: () => [...lienzo.querySelectorAll('.nombre .kilos')].slice(d.lifts.length).map(n => n.textContent),
    hoy: () => Number(lienzo.querySelector('.hoy')!.getAttribute('x1'))
  };
}

test('la primera vez recorre el camino y celebra los récords', async () => {
  const c = await pintar();
  const principio = c.hoy();
  expect(c.cifras()).toEqual(['60 kg', '']); // La sentadilla empieza más tarde.
  cuadro(1000);
  cuadro(1000 + 3000); // La mitad: el día 16.
  expect(c.cifras()).toEqual(['70 kg', '90 kg']);
  expect(c.hoy()).toBeGreaterThan(principio);
  expect(ondas).toBe(1); // El primer peso de cada uno no se celebra.
  cuadro(1000 + 6000);
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
  expect(ondas).toBe(3);
  expect(cuadros.size).toBe(0);
});

test('al volver no se repite sola, pero se puede pedir', async () => {
  (await pintar()).unmount();
  expect(cuadros.size).toBe(0); // Al irse, para.
  const c = await pintar();
  expect(cuadros.size).toBe(0);
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
  fireEvent.click(screen.getByRole('button', { name: /Repetir/ }));
  cuadro(0);
  expect(c.cifras()[0]).toBe('60 kg');
});

test('con el movimiento reducido no hay animación ni forma de pedirla', async () => {
  vi.stubGlobal('matchMedia', (media: string) => ({ matches: media.includes('reduced-motion'), media }));
  const c = await pintar();
  expect(cuadros.size).toBe(0);
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
  expect(screen.queryByRole('button', { name: /Repetir/ })).toBeNull();
});

test('se recorre con las flechas y con el puntero', async () => {
  const c = await pintar();
  fireEvent.pointerMove(c.lienzo, { clientX: 640 });
  expect(cuadros.size).toBe(1); // Pasar por encima no corta la entrada.
  fireEvent.keyDown(c.lienzo, { key: 'ArrowRight' });
  expect(cuadros.size).toBe(0);
  expect(c.cifras()).toEqual(['70 kg', '90 kg']);
  fireEvent.keyDown(c.lienzo, { key: 'End' });
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
  fireEvent.keyDown(c.lienzo, { key: 'ArrowLeft' });
  expect(c.cifras()).toEqual(['65 kg', '90 kg']);
  fireEvent.keyDown(c.lienzo, { key: 'Home' });
  expect(c.cifras()[0]).toBe('60 kg');
  fireEvent.pointerDown(c.lienzo, { clientX: 640 });
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
  fireEvent.pointerMove(c.lienzo, { clientX: 0 });
  expect(c.cifras()[0]).toBe('60 kg');
  fireEvent.pointerLeave(c.lienzo);
  expect(c.cifras()).toEqual(['80 kg', '100 kg']);
});

test('sin historial enseña un ejemplo y lo dice', async () => {
  await pintar({ unit: 'Kg', lifts: [] });
  expect(screen.getByText('Datos de ejemplo')).toBeTruthy();
  expect(screen.queryByText('Ver los datos')).toBeNull();
});

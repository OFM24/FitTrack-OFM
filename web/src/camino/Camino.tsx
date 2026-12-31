// El camino de los básicos: cada levantamiento es un disco que rueda por la línea de sus pesos, desde la primera sesión hasta hoy.
// Al terminar queda como gráfico, y se recorre con el ratón, el dedo o las flechas.
import { Boton, Etiqueta, Icono, fechaCorta, numero } from '@ofm24/ui';
import { useMemo } from 'react';
import type { LiftPaths } from '../api.gen';
import { UNIDADES } from '../textos';
import { ABAJO, ARRIBA, IZQUIERDA, RADIO, componer, type Escena } from './escena';
import { gestos } from './gestos';
import type { Dibujo } from './movimiento';
import { ejemplo, preparar, type Levantamiento } from './trazado';
import { useMedidas } from './useMedidas';
import { useRecorrido } from './useRecorrido';

const mejor = (l: Levantamiento) => Math.max(...l.puntos.map(p => p.kilos));

export function Camino({ datos: propios }: { datos: LiftPaths }) {
  const inventado = !propios.lifts.some(l => l.points.length > 1);
  const datos = useMemo(() => (inventado ? ejemplo() : propios), [inventado, propios]);
  const unidad = UNIDADES[datos.unit];
  const lineas = useMemo(() => preparar(datos), [datos]);
  const fechas = useMemo(() => [...new Set(lineas.flatMap(l => l.puntos.map(p => p.t)))].sort((a, b) => a - b), [lineas]);
  const inicio = fechas[0]!;
  const fin = fechas.at(-1)!;

  const { lienzo, medidor, medidas } = useMedidas(lineas);
  const escena = useMemo(() => componer(lineas, inicio, fin, medidas), [lineas, inicio, fin, medidas]);
  const recorrido = useRecorrido(escena, inicio, fin, unidad);

  const pesos = lineas.map(l => `${l.nombre}: de ${numero(l.puntos[0]!.kilos)} a ${numero(l.puntos.at(-1)!.kilos)} ${unidad}`);
  return (
    <figure className="panel camino">
      <figcaption className="fila">
        <div className="crece">
          <h2>Tu camino con la barra</h2>
          <p className="pequeno">
            {inventado
              ? 'Así se verá el tuyo cuando entrenes sentadilla, banca, peso muerto, press militar o remo con barra.'
              : `Peso máximo de cada sesión, desde el ${fechaCorta(inicio)}`}
          </p>
        </div>
        {inventado && <Etiqueta>Datos de ejemplo</Etiqueta>}
        {!recorrido.quieto && (
          <Boton variante="enlace" onClick={recorrido.animar}>
            <Icono nombre="sincronizar" />
            Repetir
          </Boton>
        )}
      </figcaption>
      <svg
        ref={lienzo}
        className="lienzo"
        role="img"
        tabIndex={0}
        viewBox={`0 0 ${medidas.ancho || 1} ${medidas.alto || 1}`}
        {...gestos(recorrido, fechas, medidas)}
        aria-label={`Peso máximo por sesión. ${pesos.join('. ')}. Las flechas recorren las sesiones.`}
      >
        <g ref={medidor} visibility="hidden" aria-hidden="true">
          {lineas.map(l => (
            <NombreMasLargo key={l.nombre} linea={l} unidad={unidad} />
          ))}
        </g>
        {escena && <Paisaje escena={escena} dibujo={recorrido.dibujo} />}
      </svg>
      {!inventado && <Datos lineas={lineas} unidad={unidad} />}
    </figure>
  );
}

/** Si algún peso lleva decimales, se mide como si los llevara el mayor: así caben todos. */
function NombreMasLargo({ linea, unidad }: { linea: Levantamiento; unidad: string }) {
  const mayor = mejor(linea);
  const conDecimales = linea.puntos.some(p => p.kilos % 1) && mayor % 1 === 0;
  return (
    <text className="nombre">
      {linea.nombre}{' '}
      <tspan className="kilos">
        {numero(mayor)}
        {conDecimales && ',5'} {unidad}
      </tspan>
    </text>
  );
}

/** Lo fijo y, por encima, las piezas que después coloca el recorrido. */
function Paisaje({ escena, dibujo }: { escena: Escena; dibujo: Dibujo }) {
  const { ancho, alto, derecha, x, y, guias, vias } = escena;
  return (
    <>
      {guias.map(g => (
        <g key={g}>
          <line className="guia" x1={IZQUIERDA - 8} x2={ancho - derecha + 8} y1={y(g)} y2={y(g)} />
          <text className="eje" x={0} y={y(g) + 4}>
            {numero(g)}
          </text>
        </g>
      ))}
      <line
        ref={n => {
          dibujo.hoy = n;
        }}
        className="hoy"
        y1={ARRIBA}
        y2={alto - ABAJO}
      />
      <text
        ref={n => {
          dibujo.cuando = n;
        }}
        y={alto - 8}
        textAnchor="middle"
      />
      {vias.map(v => (
        <path key={v.nombre} className="via" d={v.d} />
      ))}
      {vias.map((v, i) => {
        const piezas = (dibujo.piezas[i] ??= { hitos: [], vistos: -1 });
        return (
          <g key={v.nombre}>
            <path
              ref={n => {
                piezas.recorrido = n;
              }}
              className="recorrido"
              d={v.d}
              strokeDasharray={`${v.total} ${v.total + 10}`}
            />
            {v.puntos.map(
              (h, k) =>
                v.conHitos &&
                h.record &&
                k > 0 && (
                  <circle
                    key={h.t}
                    ref={n => {
                      piezas.hitos[k] = n;
                    }}
                    className="hito"
                    cx={x(h.t)}
                    cy={y(h.kilos)}
                    r={3.5}
                  />
                )
            )}
          </g>
        );
      })}
      <g
        ref={n => {
          dibujo.ondas = n;
        }}
      />
      {vias.map((v, i) => (
        <g
          key={v.nombre}
          ref={n => {
            dibujo.piezas[i]!.disco = n;
          }}
          className="disco"
        >
          <circle r={RADIO} />
          <path d={`M0 ${4 - RADIO}V-6M0 ${RADIO - 4}V6`} />
          <circle r={3} />
        </g>
      ))}
      {vias.map((v, i) => (
        <text
          key={v.nombre}
          ref={n => {
            dibujo.piezas[i]!.nombre = n;
          }}
          className="nombre"
        >
          {v.nombre}{' '}
          <tspan
            ref={n => {
              dibujo.piezas[i]!.cifra = n;
            }}
            className="kilos"
          />
        </text>
      ))}
    </>
  );
}

function Datos({ lineas, unidad }: { lineas: readonly Levantamiento[]; unidad: string }) {
  return (
    <details>
      <summary>Ver los datos</summary>
      <table>
        <thead>
          <tr>
            {['Levantamiento', 'Primera sesión', 'Mejor', 'Última'].map(t => (
              <th key={t} scope="col">
                {t}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {lineas.map(l => (
            <tr key={l.nombre}>
              <th scope="row">{l.nombre}</th>
              {[l.puntos[0]!.kilos, mejor(l), l.puntos.at(-1)!.kilos].map((k, i) => (
                <td key={i}>
                  {numero(k)} {unidad}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </details>
  );
}

import { Cifras, Linea, Lista, Tabla, Vacio, numero } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { consultas } from '../servidor';
import { EQUIPOS, MUSCULOS, PATRONES, RECORDS, UNIDADES, consejo, fecha, tiempo, valorRecord } from '../textos';

export function Ejercicio() {
  const { id = '' } = useParams(), { data } = useSuspenseQuery(consultas.evolucion(id)), { exercise: e, points, records, suggestion } = data, u = UNIDADES[data.unit];
  const medidas = ([['oneRepMax', '1RM estimado', v => `${numero(v)} ${u}`], ['maxWeight', 'Peso máximo', v => `${numero(v)} ${u}`], ['volume', 'Volumen por sesión', v => `${numero(v, 0)} ${u}`], ['maxReps', 'Más repeticiones en una serie', v => `${numero(v, 0)} rep.`], ['longestHold', 'Más tiempo en una serie', tiempo]] as const satisfies readonly (readonly [string, string, (v: number) => string])[])
    .filter(([clave]) => points.some(p => (p[clave] ?? 0) > 0));
  const [elegida, setElegida] = useState<string>(), medida = medidas.find(([clave]) => clave === elegida) ?? medidas[0];
  const vigentes = records.filter((r, i) => records.findIndex(x => x.kind === r.kind) === i);
  return <>
    <Link to="/ejercicios">Todos los ejercicios</Link>
    <div><h1>{e.name}</h1><p className="suave">{[MUSCULOS[e.primaryMuscle], EQUIPOS[e.equipment], PATRONES[e.pattern]].join(' · ')}</p></div>
    {points.length === 0 ? <Vacio icono="pesa"><p>Cuando termines un entrenamiento con este ejercicio verás aquí tu evolución.</p></Vacio> : <>
      {suggestion && <p className="consejo"><strong>La próxima vez: {consejo(suggestion)}</strong>. {suggestion.reason}</p>}
      <Cifras datos={vigentes.map(r => [RECORDS[r.kind], valorRecord(r)] as const)} />
      {medidas.length > 1 && <div className="fila"><div className="crece corto"><Lista aria-label="Qué comparar" value={medida?.[0]} onChange={x => setElegida(x.target.value)} opciones={medidas.map(([c, t]) => [c, t] as const)} /></div></div>}
      {medida && <div className="panel relleno"><Linea key={medida[0]} titulo={medida[1]} formato={medida[2]} puntos={points.flatMap(p => { const valor = p[medida[0]]; return valor === null ? [] : [{ fecha: p.date, valor }]; })} /></div>}
      <Tabla columnas={['Sesión', ...medidas.map(m => m[1])]}>{points.toReversed().map(p => <tr key={p.sessionId}><td><Link to={`/historial/${p.sessionId}`}>{fecha(p.date)}</Link></td>{medidas.map(([clave, , formato]) => <td key={clave}>{p[clave] ? formato(p[clave]) : '—'}</td>)}</tr>)}</Tabla>
    </>}
  </>;
}

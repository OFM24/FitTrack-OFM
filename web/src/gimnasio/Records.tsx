import { Cifras, Tabla, Vacio } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import type { RecordView } from '../api.gen';
import { consultas } from '../servidor';
import { RECORDS, fecha, nombreRecord, valorRecord } from '../textos';

const origen = (r: RecordView) => (r.exerciseId ? `/historial/${r.sourceId}` : `/correr/${r.sourceId}`);

export function Records() {
  const {
    data: { current, history }
  } = useSuspenseQuery(consultas.records);
  const correr = current.filter(r => !r.exerciseId);
  const ejercicios = [
    ...Map.groupBy(
      current.filter(r => r.exerciseId),
      r => r.exerciseId
    )
  ];
  return (
    <>
      <h1 className="titular">Récords</h1>
      {current.length === 0 ? (
        <Vacio icono="trofeo">
          <p>Tus mejores marcas aparecerán al terminar un entrenamiento o apuntar una carrera.</p>
        </Vacio>
      ) : (
        <>
          {correr.length > 0 && (
            <section className="panel relleno bloque">
              <h2>Running</h2>
              <Cifras datos={correr.map(r => [RECORDS[r.kind], <Link to={origen(r)}>{valorRecord(r)}</Link>] as const)} />
            </section>
          )}
          {ejercicios.length > 0 && (
            <div className="fichas">
              {ejercicios.map(([id, rs]) => (
                <section key={id} className="panel">
                  <h2>
                    <Link to={`/ejercicios/${id}`}>{rs[0]!.exerciseName}</Link>
                  </h2>
                  <Cifras datos={rs.map(r => [RECORDS[r.kind], valorRecord(r)] as const)} />
                </section>
              ))}
            </div>
          )}
          <h2>Cómo has ido mejorando</h2>
          <Tabla movil="compacta" columnas={['Fecha', 'Marca', 'Valor', 'Antes']}>
            {history.map((r, i) => (
              <tr key={i}>
                <td>
                  <Link to={origen(r)}>{fecha(r.achievedAt)}</Link>
                </td>
                <td>{nombreRecord(r)}</td>
                <td className="clave">{valorRecord(r)}</td>
                <td>
                  {r.previous === null ? (
                    'Primera marca'
                  ) : (
                    <>
                      <span className="solo-movil">antes </span>
                      {valorRecord(r, r.previous)}
                    </>
                  )}
                </td>
              </tr>
            ))}
          </Tabla>
        </>
      )}
    </>
  );
}

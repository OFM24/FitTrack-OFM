import { Barras, Cifras, Columnas, Vacio, fechaCorta, numero } from '@ofm24/ui';
import { useSuspenseQueries } from '@tanstack/react-query';
import { Link } from 'react-router';
import type { WeekSummary } from '../api.gen';
import { Camino } from '../camino/Camino';
import { consultas } from '../servidor';
import { MUSCULOS, UNIDADES, nombreRecord, valorRecord } from '../textos';

export function Inicio() {
  const [{ data: basicos }, { data: resumen }, { data: activa }] = useSuspenseQueries({
    queries: [consultas.basicos, consultas.resumen, consultas.activa]
  });
  const { weeks, muscles, recentRecords } = resumen;
  const semana = weeks.at(-1)!;
  const u = UNIDADES[resumen.unit];
  const hayPesas = weeks.some(s => s.volume > 0);
  const hayCarreras = weeks.some(s => s.kilometers > 0);
  const porSemana = (valor: (s: WeekSummary) => number) =>
    weeks.map(s => ({ etiqueta: fechaCorta(s.monday + 'T00:00:00'), valor: valor(s) }));
  return (
    <>
      <Camino datos={basicos} />
      <div className="fila">
        <h1 className="crece titular">Esta semana</h1>
        <Link className="boton" to="/correr">
          Apuntar carrera
        </Link>
        {!activa && (
          <Link className="boton" to="/entrenar">
            Entrenar
          </Link>
        )}
      </div>
      {activa && (
        <div className="panel relleno fila">
          <div className="crece">
            <strong>{activa.name}</strong>
            <div className="suave">Entrenamiento en curso</div>
          </div>
          <Link className="boton" to="/entrenar">
            Seguir
          </Link>
        </div>
      )}
      <Cifras
        datos={[
          ['Entrenamientos', semana.workouts],
          ['Volumen', numero(semana.volume, 0), u],
          ['Carreras', semana.runs],
          ['Distancia', numero(semana.kilometers), 'km']
        ]}
      />
      {!hayPesas && !hayCarreras && (
        <Vacio icono="pesa">
          <p>Termina un entrenamiento o apunta una carrera y verás aquí tu progreso de las últimas ocho semanas.</p>
        </Vacio>
      )}
      <div className="dos">
        {hayPesas && (
          <div className="panel relleno">
            <Columnas titulo={`Volumen por semana, en ${u}`} datos={porSemana(s => s.volume)} unidad={u} />
          </div>
        )}
        {muscles.length > 0 && (
          <div className="panel relleno">
            <Barras
              titulo="Por músculo, últimas cuatro semanas"
              datos={muscles.map(m => ({ etiqueta: MUSCULOS[m.muscle], valor: m.volume }))}
              unidad={u}
            />
          </div>
        )}
      </div>
      <div className="dos reves">
        {hayCarreras && (
          <div className="panel relleno">
            <Columnas titulo="Kilómetros por semana" datos={porSemana(s => s.kilometers)} unidad="km" />
          </div>
        )}
        {recentRecords.length > 0 && (
          <div className="panel relleno bloque">
            <h2>Últimos récords</h2>
            <ul className="series">
              {recentRecords.map((r, i) => (
                <li key={i}>
                  <span>{nombreRecord(r)}</span>
                  <strong>{valorRecord(r)}</strong>
                  <span className="fin suave pequeno">{fechaCorta(r.achievedAt)}</span>
                </li>
              ))}
            </ul>
          </div>
        )}
      </div>
    </>
  );
}

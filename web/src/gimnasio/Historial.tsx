import { Boton, Etiqueta, Vacio } from '@ofm24/ui';
import { useSuspenseInfiniteQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import type { SessionSummary } from '../api.gen';
import { porPaginas } from '../servidor';
import { fecha } from '../textos';

export function Historial() {
  const { data, hasNextPage, fetchNextPage } = useSuspenseInfiniteQuery(porPaginas<SessionSummary>('sesiones'));
  const sesiones = data.pages.flat();
  return (
    <>
      <h1 className="titular">Historial</h1>
      {sesiones.length === 0 ? (
        <Vacio icono="pesa">
          <p>Aquí aparecerán tus entrenamientos terminados.</p>
          <Link className="boton" to="/entrenar">
            Entrenar
          </Link>
        </Vacio>
      ) : (
        <ul className="panel lista">
          {sesiones.map(s => (
            <li key={s.id}>
              <Link className="fila-enlace" to={`/historial/${s.id}`}>
                <div className="crece">
                  <strong>{s.name}</strong> {s.status === 'Cancelled' && <Etiqueta>Cancelada</Etiqueta>}
                  <div className="suave pequeno">{s.exercises.join(', ') || 'Sin ejercicios'}</div>
                </div>
                <div className="suave">
                  {fecha(s.startedAt)}
                  <div className="pequeno">{s.sets} series</div>
                </div>
              </Link>
            </li>
          ))}
        </ul>
      )}
      {hasNextPage && (
        <div>
          <Boton onClick={() => fetchNextPage({ throwOnError: true })}>Ver más</Boton>
        </div>
      )}
    </>
  );
}

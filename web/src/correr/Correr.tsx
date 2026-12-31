import { Boton, Casilla, Etiqueta, Icono, Vacio, avisar, mensajeDe, useDialogo } from '@ofm24/ui';
import { useSuspenseInfiniteQuery, useSuspenseQueries } from '@tanstack/react-query';
import { useEffect } from 'react';
import { Link } from 'react-router';
import type { RunView, StravaStatus, SyncResult } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api, consultas, porPaginas } from '../servidor';
import { CARRERAS, fecha, hora, tiempo } from '../textos';
import { EditarCarrera } from './EditarCarrera';
import { km, resumenStrava, ritmo } from './textos';

const sincronizar = () => api<SyncResult>('POST', '/strava/sincronizar', {});

export function Correr() {
  const [{ data: strava, refetch: leerStrava }] = useSuspenseQueries({ queries: [consultas.strava] });
  const { data, hasNextPage, fetchNextPage, refetch } = useSuspenseInfiniteQuery(porPaginas<RunView>('carreras'));
  const carreras = data.pages.flat();
  const [dialogo, abrir] = useDialogo();
  const recargar = () => Promise.all([leerStrava(), refetch()]);

  // Al entrar se trae lo nuevo, como mucho una vez por hora.
  useEffect(() => {
    if (!strava.connected || (strava.lastSyncAt && Date.now() - Date.parse(strava.lastSyncAt) <= 36e5)) return;
    let aqui = true;
    sincronizar()
      .then(async r => {
        if (aqui) {
          avisar(resumenStrava(r));
          await recargar();
        }
      })
      .catch(e => {
        if (aqui) avisar(mensajeDe(e), true);
      });
    return () => {
      aqui = false;
    };
  }, []);

  return (
    <>
      <div className="fila">
        <h1 className="crece titular">Correr</h1>
        <Boton variante="principal" onClick={() => abrir(<EditarCarrera alGuardar={recargar} />)}>
          <Icono nombre="mas" />
          Apuntar carrera
        </Boton>
      </div>
      {strava.available && <PanelStrava estado={strava} recargar={recargar} abrir={abrir} />}
      {carreras.length === 0 ? (
        <Vacio icono="correr">
          <p>Apunta tu primera carrera{strava.available && ' o conecta Strava para traer las que ya tienes'}.</p>
        </Vacio>
      ) : (
        <ul className="panel lista">
          {carreras.map(c => (
            <li key={c.id}>
              <Link className="fila-enlace" to={`/correr/${c.id}`}>
                <div className="crece">
                  <strong>{c.title}</strong> <Etiqueta>{CARRERAS[c.type]}</Etiqueta>
                  <div className="suave pequeno">
                    {fecha(c.startedAt)}
                    {c.source === 'Strava' && ' · Strava'}
                  </div>
                </div>
                <div>
                  <strong>{km(c.meters)} km</strong>
                  <div className="suave pequeno">
                    {tiempo(c.seconds)} · {ritmo(c.paceSeconds)}
                  </div>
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
      {dialogo}
    </>
  );
}

function situacion(s: StravaStatus) {
  if (!s.connected) return 'Trae tus carreras con sus parciales, sin apuntarlas a mano.';
  return s.lastSyncAt
    ? `Sincronizado el ${fecha(s.lastSyncAt)} a las ${hora(s.lastSyncAt)}`
    : 'Conectado. Falta la primera sincronización.';
}

const PanelStrava = ({
  estado: s,
  recargar,
  abrir
}: {
  estado: StravaStatus;
  recargar: () => Promise<unknown>;
  abrir: (dialogo: React.ReactNode) => void;
}) => (
  <div className="panel relleno fila">
    <div className="crece">
      <strong>Strava</strong>
      {s.simulated && (
        <>
          {' '}
          <Etiqueta>Datos de prueba</Etiqueta>
        </>
      )}
      <div className="suave">{situacion(s)}</div>
    </div>
    {s.connected ? (
      <>
        <Boton
          onClick={async () => {
            avisar(resumenStrava(await sincronizar()));
            await recargar();
          }}
        >
          <Icono nombre="sincronizar" />
          Sincronizar
        </Boton>
        <Boton
          variante="enlace"
          onClick={() =>
            abrir(
              <Dialogo
                titulo="Desconectar Strava"
                boton="Desconectar"
                peligro
                enviar={async datos => {
                  await api('DELETE', `/strava?borrarCarreras=${datos.has('borrar')}`);
                  await recargar();
                }}
              >
                <p>FitTrack dejará de tener acceso a tu cuenta de Strava.</p>
                <Casilla name="borrar" texto="Borrar también las carreras importadas" />
              </Dialogo>
            )
          }
        >
          Desconectar
        </Boton>
      </>
    ) : (
      <Boton
        onClick={async () => {
          location.href = (await api<{ url: string }>('POST', '/strava/conectar', {})).url;
        }}
      >
        Conectar con Strava
      </Boton>
    )}
  </div>
);

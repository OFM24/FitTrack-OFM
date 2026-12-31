import { Boton, Icono, Vacio, useDialogo } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { Confirmar } from '../dialogos';
import { api, consultas } from '../servidor';
import { objetivo } from './series';

export function Rutinas() {
  const { data: rutinas, refetch } = useSuspenseQuery(consultas.rutinas);
  const [dialogo, abrir] = useDialogo();
  return (
    <>
      <div className="fila">
        <h1 className="crece titular">Rutinas</h1>
        <Link className="boton" to="/rutinas/nueva">
          <Icono nombre="mas" />
          Nueva rutina
        </Link>
      </div>
      {rutinas.length === 0 ? (
        <Vacio icono="pesa">
          <p>Prepara una rutina, como empuje, tirón y pierna, para empezar cada día con los ejercicios y objetivos puestos.</p>
        </Vacio>
      ) : (
        <div className="fichas">
          {rutinas.map(r => (
            <div key={r.id} className="panel">
              <div className="bloque">
                <h2>{r.name}</h2>
                {r.notes && <p className="suave">{r.notes}</p>}
                <ul className="series">
                  {r.exercises.map((e, i) => (
                    <li key={i}>
                      <span className="crece">
                        {e.name}
                        {e.archived && ' (archivado)'}
                      </span>
                      <span className="fin suave pequeno">{objetivo(e.target)}</span>
                    </li>
                  ))}
                </ul>
              </div>
              <div className="fila">
                <Link className="boton" to={`/rutinas/${r.id}`}>
                  Editar
                </Link>
                <Boton
                  variante="enlace"
                  onClick={() =>
                    abrir(
                      <Confirmar
                        titulo="Borrar la rutina"
                        texto={`Se borra «${r.name}». Lo que ya entrenaste con ella se conserva.`}
                        boton="Borrar"
                        enviar={async () => {
                          await api('DELETE', `/rutinas/${r.id}`);
                          await refetch();
                        }}
                      />
                    )
                  }
                >
                  Borrar
                </Boton>
              </div>
            </div>
          ))}
        </div>
      )}
      {dialogo}
    </>
  );
}

import { Boton, Icono, type NombreIcono } from '@ofm24/ui';
import { Link, useOutletContext } from 'react-router';
import { useYo } from '../sesion';

const PAGINAS: readonly (readonly [destino: string, texto: string, icono: NombreIcono])[] = [
  ['/rutinas', 'Rutinas', 'hecho'],
  ['/ejercicios', 'Ejercicios', 'pesa'],
  ['/records', 'Récords', 'trofeo'],
  ['/perfil', 'Mi perfil', 'editar']
];

/** Lo que no cabe en el menú de abajo del móvil. */
export function Mas() {
  const yo = useYo();
  const salir = useOutletContext<() => Promise<void>>();
  return (
    <>
      <div>
        <h1 className="titular">Más</h1>
        {yo.name && <p className="suave">Has entrado como {yo.name}.</p>}
      </div>
      <ul className="panel lista">
        {PAGINAS.map(([destino, texto, icono]) => (
          <li key={destino}>
            <Link className="fila-enlace" to={destino}>
              <strong>
                <Icono nombre={icono} /> {texto}
              </strong>
              <Icono nombre="seguir" />
            </Link>
          </li>
        ))}
      </ul>
      <div>
        <Boton onClick={salir}>
          <Icono nombre="salir" />
          Salir
        </Boton>
      </div>
    </>
  );
}

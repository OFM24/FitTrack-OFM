import { Boton, Campo, Formulario, Lista, avisar } from '@ofm24/ui';
import { useSuspenseQuery } from '@tanstack/react-query';
import type { ProfileData, WeightUnit } from '../api.gen';
import { api, consultas } from '../servidor';
import { UNIDADES, escrito, leerNumero, leerTiempo, obligatorio, texto, tiempo } from '../textos';

/** Los cuatro límites de unas zonas, o ninguno. */
export function leerZonas(datos: FormData, nombre: string, titulo: string, convertir: (escrito: string) => number | null) {
  const escritos = datos.getAll(nombre).map(t => String(t).trim());
  if (escritos.every(t => !t)) return null;
  if (escritos.some(t => !t)) throw new Error(`Rellena los cuatro límites de ${titulo}, o déjalos todos vacíos.`);
  return escritos.map(t => obligatorio(convertir(t), 'un límite'));
}

const Zonas = ({
  nombre,
  valores,
  ejemplo
}: {
  nombre: string;
  valores: readonly (string | number)[] | null | undefined;
  ejemplo: readonly string[];
}) => (
  <div className="campos">
    {ejemplo.map((e, i) => (
      <Campo key={i} texto={`De la zona ${i + 1} a la ${i + 2}`}>
        <input name={nombre} autoComplete="off" placeholder={e} defaultValue={valores?.[i]} />
      </Campo>
    ))}
  </div>
);

export function Perfil({ alCambiar }: { alCambiar: (unidad: WeightUnit) => void }) {
  const { data: p } = useSuspenseQuery(consultas.perfil);
  const guardar = async (datos: FormData) => {
    const kilos = leerNumero(texto(datos, 'peso'), 'El peso corporal');
    const preferredUnit = texto(datos, 'unidad') as WeightUnit;
    const perfil: ProfileData = {
      preferredUnit,
      bodyWeight: kilos === null ? null : { value: kilos, unit: texto(datos, 'unidadPeso') as WeightUnit },
      heartRateZones: leerZonas(datos, 'fc', 'pulsaciones', t => leerNumero(t, 'La zona')),
      paceZones: leerZonas(datos, 'ritmo', 'ritmo', t => leerTiempo(t, 'La zona'))
    };
    await api('PUT', '/perfil', perfil);
    alCambiar(preferredUnit);
    avisar('Perfil guardado.');
  };
  return (
    <>
      <h1 className="titular">Mi perfil</h1>
      <p className="suave">Tu nombre, tu correo y tu contraseña se gestionan en el SSO.</p>
      <Formulario
        enviar={guardar}
        pie={ocupado => (
          <div>
            <Boton type="submit" variante="principal" disabled={ocupado}>
              Guardar
            </Boton>
          </div>
        )}
      >
        <div className="panel relleno bloque">
          <div className="campos">
            <Campo texto="Ver los pesos en">
              <Lista name="unidad" opciones={{ Kg: 'Kilogramos', Lb: 'Libras' }} defaultValue={p.preferredUnit} />
            </Campo>
            <Campo texto="Peso corporal (opcional)">
              <span className="junto">
                <input name="peso" inputMode="decimal" autoComplete="off" defaultValue={escrito(p.bodyWeight?.value)} />
                <Lista name="unidadPeso" aria-label="Unidad" opciones={UNIDADES} defaultValue={p.bodyWeight?.unit ?? p.preferredUnit} />
              </span>
            </Campo>
          </div>
        </div>
        <div className="panel relleno bloque">
          <h2>Zonas de pulsaciones</h2>
          <p className="suave">Pulsaciones por minuto a las que cambias de zona, de menor a mayor.</p>
          <Zonas nombre="fc" valores={p.heartRateZones} ejemplo={['120', '140', '160', '175']} />
        </div>
        <div className="panel relleno bloque">
          <h2>Zonas de ritmo</h2>
          <p className="suave">Minutos por kilómetro, del más lento al más rápido.</p>
          <Zonas nombre="ritmo" valores={p.paceZones?.map(tiempo)} ejemplo={['6:00', '5:30', '5:00', '4:30']} />
        </div>
      </Formulario>
    </>
  );
}

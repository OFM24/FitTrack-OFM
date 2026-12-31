import { Boton, Campo, Lista, Vacio, useDialogo } from '@ofm24/ui';
import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { useEffect } from 'react';
import { Link } from 'react-router';
import type { SessionView, StartData, TemplateView } from '../api.gen';
import { Dialogo } from '../dialogos';
import { api, consultas } from '../servidor';
import { deCampo, paraCampo, texto } from '../textos';
import { EnCurso } from './EnCurso';
import { olvidarBorradores } from './FormularioSerie';
import { pararDescanso } from './Descanso';

export function Entrenar() {
  const { data: activa } = useSuspenseQuery(consultas.activa);
  return activa ? <EnCurso sesion={activa} /> : <Empezar />;
}

function Empezar() {
  const { data: rutinas } = useSuspenseQuery(consultas.rutinas);
  const cliente = useQueryClient();
  const [dialogo, abrir] = useDialogo();
  useEffect(pararDescanso, []);
  const empezar = async (datos: StartData) => {
    const nueva = await api<SessionView>('POST', '/sesiones', datos);
    olvidarBorradores();
    cliente.setQueryData(consultas.activa.queryKey, nueva);
  };
  return (
    <>
      <div className="fila">
        <h1 className="crece titular">Entrenar</h1>
        <Boton onClick={() => abrir(<Atrasado rutinas={rutinas} empezar={empezar} />)}>Apuntar uno pasado</Boton>
        <Boton variante="principal" onClick={() => empezar({})}>
          Entrenamiento libre
        </Boton>
      </div>
      {rutinas.length === 0 ? (
        <Vacio icono="pesa">
          <p>Aún no tienes rutinas. Empieza libre y añade ejercicios sobre la marcha, o prepara una.</p>
          <Link className="boton" to="/rutinas/nueva">
            Crear una rutina
          </Link>
        </Vacio>
      ) : (
        <div className="fichas">
          {rutinas.map(r => (
            <div key={r.id} className="panel">
              <div>
                <h2>{r.name}</h2>
                <p className="suave">{r.exercises.map(e => e.name).join(', ')}</p>
              </div>
              <div>
                <Boton variante="principal" onClick={() => empezar({ templateId: r.id })}>
                  Empezar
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

const Atrasado = ({ rutinas, empezar }: { rutinas: readonly TemplateView[]; empezar: (datos: StartData) => Promise<void> }) => (
  <Dialogo
    titulo="Apuntar un entrenamiento pasado"
    boton="Continuar"
    enviar={datos => empezar({ startedAt: deCampo(texto(datos, 'inicio')), templateId: texto(datos, 'rutina') || null })}
  >
    <Campo texto="Cuándo empezó">
      <input
        type="datetime-local"
        name="inicio"
        required
        max={paraCampo(new Date())}
        defaultValue={paraCampo(new Date(Date.now() - 864e5))}
      />
    </Campo>
    <Campo texto="Rutina">
      <Lista name="rutina" opciones={[['', 'Ninguna, entrenamiento libre'], ...rutinas.map(r => [r.id, r.name] as const)]} />
    </Campo>
    <p className="suave pequeno">Después anotas las series como siempre, y al terminar indicas la hora de fin.</p>
  </Dialogo>
);

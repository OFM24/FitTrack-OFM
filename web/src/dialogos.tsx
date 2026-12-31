import { Dialogo as Base, type PropsDialogo } from '@ofm24/ui';

// «Volver» y no «Cancelar»: aquí se cancelan entrenamientos.
export const Dialogo = (props: PropsDialogo) => <Base cerrarTexto="Volver" {...props} />;
export const Confirmar = ({ titulo, texto, boton, enviar }: { titulo: string; texto: string; boton: string; enviar: () => unknown }) => (
  <Dialogo titulo={titulo} boton={boton} peligro enviar={enviar}>
    <p>{texto}</p>
  </Dialogo>
);

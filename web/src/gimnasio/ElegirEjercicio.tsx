import { useState } from 'react';
import type { ExerciseView } from '../api.gen';
import { Dialogo } from '../dialogos';
import { MUSCULOS, sinTildes } from '../textos';

export function ElegirEjercicio({ ejercicios, alElegir }: { ejercicios: readonly ExerciseView[]; alElegir: (e: ExerciseView) => unknown }) {
  const [buscado, setBuscado] = useState('');
  const vistos = ejercicios.filter(e => sinTildes(`${e.name} ${MUSCULOS[e.primaryMuscle]}`).includes(sinTildes(buscado.trim())));
  return (
    <Dialogo titulo="Añadir ejercicio" boton="Añadir" enviar={datos => alElegir(ejercicios.find(e => e.id === datos.get('ejercicio'))!)}>
      <input
        type="search"
        placeholder="Buscar por nombre o músculo"
        aria-label="Buscar ejercicio"
        value={buscado}
        onChange={e => setBuscado(e.target.value)}
      />
      <div className="selector">
        <select name="ejercicio" size={8} required aria-label="Ejercicio">
          {vistos.map(e => (
            <option key={e.id} value={e.id}>
              {e.name} ({MUSCULOS[e.primaryMuscle].toLowerCase()})
            </option>
          ))}
        </select>
      </div>
    </Dialogo>
  );
}

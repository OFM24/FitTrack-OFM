# Diseño

## Capas

Hexagonal: las dependencias van siempre hacia el dominio, y la API llega a los datos solo a través de los casos de uso. Un test falla si algo de esto deja de cumplirse.

| Proyecto | Contenido | Depende de |
| --- | --- | --- |
| `FitTrack.Domain` | Agregados, objetos de valor, servicios de dominio, eventos y puertos de persistencia | Nada |
| `FitTrack.Application` | Casos de uso, manejadores de eventos y puertos hacia Strava y el cifrado | `Domain` |
| `Artifact.FitTrack.MySql` | Artefacto SQL: scripts de esquema y datos (DbUp) y repositorios (EF Core) | `Domain` |
| `FitTrack.Strava` | Cliente de la API de Strava, y uno simulado | `Application` |
| `FitTrack.Api` | Entrada web: endpoints, acceso con el SSO, cifrado y panel | Todos |

El artefacto sigue las convenciones de [ArtifacrSQL-OFM](https://github.com/OFM24/ArtifacrSQL-OFM), pero vive aquí: aquel contiene el dominio del SSO, y compartir repositorio obligaría a publicarlos a la vez.

## Dominio

| Agregado | Contiene | Reglas principales |
| --- | --- | --- |
| `AthleteProfile` | Preferencias, `HeartRateZones`, `PaceZones` | Uno por `CoreUserId` |
| `Exercise` | Clasificación | Los globales son de solo lectura. Los propios se archivan, no se borran. Con historial no cambia cómo se miden |
| `WorkoutTemplate` | `TemplateExercise` con `ExerciseTarget` | Objetivo por repeticiones o por tiempo. Una superserie tiene al menos dos ejercicios |
| `WorkoutSession` | `ExerciseEntry` › `SetEntry` | Solo cambia en curso. Se reabre indicando el motivo. Una en curso por usuario. El fin no es anterior al inicio |
| `RunningActivity` | `RunSplit` | Distancia y duración positivas. Las métricas de una importada solo las cambia Strava |
| `PersonalRecord` | | Conserva las marcas superadas |
| `StravaConnection` | Tokens cifrados | Una por usuario |

**Objetos de valor:** `CoreUserId`, `Weight`, `Repetitions`, `Rpe` (en escala RPE o RIR), `Distance`, `Duration`, `Pace`, `DateRange`, `RepRange`. `MuscleGroup` es una enumeración. Ninguno puede existir con un valor no válido.

**Servicios:** `OneRepMaxEstimator`, `VolumeCalculator`, `ProgressiveOverload`, `BestEffort` y `PersonalRecordDetector`.

```mermaid
stateDiagram-v2
    [*] --> InProgress: empezar
    InProgress --> Completed: terminar, con alguna serie
    InProgress --> Cancelled: cancelar
    Completed --> InProgress: reabrir, con motivo
    Cancelled --> [*]
```

### Eventos

Se atienden en la misma transacción que el cambio que los provoca, y juntos: importar cien carreras recalcula los récords una vez.

| Evento | Efecto |
| --- | --- |
| `WorkoutSessionCompleted`, `WorkoutSessionReopened` | Recalcula los récords de sus ejercicios |
| `RunningActivityLogged`, `RunningActivityImportedFromStrava`, `RunningActivityDeleted` | Recalcula las mejores marcas de running |
| `PersonalRecordBroken`, `ExerciseCreated` | Quedan en el log |

El volumen no se guarda: se calcula al leer, a partir de las series.

## Base de datos

`fittrack` es independiente de `CORE`. El único enlace es `athlete_profiles.core_user_id`, que es `usuarios.Guid` y llega en el `sub` del token. No hay clave foránea entre las dos porque pueden estar en servidores distintos.

```mermaid
erDiagram
    CORE_usuarios ||..o| athlete_profiles : "Guid = core_user_id"
    athlete_profiles ||--o{ access_sessions : ""
    athlete_profiles |o--o{ exercises : "propios"
    athlete_profiles ||--o{ workout_templates : ""
    workout_templates ||--|{ template_exercises : ""
    exercises ||--o{ template_exercises : ""
    athlete_profiles ||--o{ workout_sessions : ""
    workout_templates |o--o{ workout_sessions : ""
    workout_sessions ||--o{ exercise_entries : ""
    exercises ||--o{ exercise_entries : ""
    exercise_entries ||--o{ set_entries : ""
    athlete_profiles ||--o{ running_activities : ""
    running_activities ||--o{ run_splits : ""
    athlete_profiles ||--o{ personal_records : ""
    exercises |o--o{ personal_records : ""
    athlete_profiles ||--o| strava_connections : ""
```

Tres reglas están también en la base de datos, porque el código no puede garantizarlas con peticiones simultáneas:

- `ux_runs_external`: una actividad de Strava, una vez por usuario.
- `ux_sessions_active`: una sesión en curso por usuario.
- `ux_exercises_owner_name`: un nombre de ejercicio por usuario, y otro en el catálogo.

Los scripts están en `src/Artifact.FitTrack.MySql/Migrations/Scripts` y se pueden repetir. No modifiques uno ya aplicado: añade otro con el número siguiente.

## Acceso

```mermaid
sequenceDiagram
    actor P as Persona
    participant S as SSO-OFM
    participant F as FitTrack
    P->>S: Inicia sesión
    S-->>P: Mis aplicaciones: FitTrack, si tiene el rol
    P->>F: /api/sso/entrar
    F->>S: Código de autorización con PKCE
    S-->>F: Token con sub (GUID de CORE) y roles
    F-->>P: Sesión propia de 2 horas
    S->>F: Aviso firmado al cerrar la sesión en el SSO
```

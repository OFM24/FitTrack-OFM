-- Esquema de FitTrack (MySQL 8.4). Todas las fechas son UTC y los pesos llevan la unidad en la que se anotaron.
-- Se puede ejecutar varias veces: no toca lo que ya existe.

-- Único enlace con CORE: core_user_id es usuarios.Guid. Está en otra base de datos, quizá en otro servidor, así que no hay clave foránea:
-- quien garantiza que existe es el SSO, al firmar el token. Aquí no se copian ni su nombre, ni su email, ni sus credenciales.
CREATE TABLE IF NOT EXISTS `athlete_profiles` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `core_user_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `preferred_unit` VARCHAR(2) NOT NULL DEFAULT 'Kg',
  `body_weight_value` DECIMAL(7,2) NULL,
  `body_weight_unit` VARCHAR(2) NULL,
  `heart_rate_zones` VARCHAR(40) NULL,
  `pace_zones` VARCHAR(40) NULL,
  `created_at` DATETIME(6) NOT NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `ux_athlete_core_user` (`core_user_id`),
  CONSTRAINT `ck_athlete_units` CHECK (`preferred_unit` IN ('Kg', 'Lb') AND (`body_weight_unit` IS NULL) = (`body_weight_value` IS NULL))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `access_sessions` (
  `hash` CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `core_user_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `sso_session` VARCHAR(100) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `expires_at` DATETIME(6) NOT NULL,
  PRIMARY KEY (`hash`),
  KEY `ix_access_sso_session` (`sso_session`),
  KEY `ix_access_expires` (`expires_at`),
  CONSTRAINT `fk_access_athlete` FOREIGN KEY (`core_user_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- owner_id nulo: catálogo global. MySQL no considera iguales dos nulos, de ahí la columna owner_key para que el nombre sea único.
CREATE TABLE IF NOT EXISTS `exercises` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `owner_key` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci GENERATED ALWAYS AS (IFNULL(`owner_id`, 'global')) VIRTUAL,
  `name` VARCHAR(100) NOT NULL,
  `primary_muscle` VARCHAR(20) NOT NULL,
  `secondary_muscles` JSON NOT NULL,
  `equipment` VARCHAR(20) NOT NULL,
  `pattern` VARCHAR(20) NOT NULL,
  `load_type` VARCHAR(20) NOT NULL,
  `archived_at` DATETIME(6) NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `ux_exercises_owner_name` (`owner_key`, `name`),
  KEY `ix_exercises_owner` (`owner_id`),
  CONSTRAINT `ck_exercises_load` CHECK (`load_type` IN ('Barbell', 'Dumbbell', 'Machine', 'Bodyweight', 'Time')),
  CONSTRAINT `ck_exercises_global` CHECK (`owner_id` IS NOT NULL OR `archived_at` IS NULL),
  CONSTRAINT `fk_exercises_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `workout_templates` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `name` VARCHAR(100) NOT NULL,
  `notes` VARCHAR(1000) NULL,
  PRIMARY KEY (`id`),
  KEY `ix_templates_owner` (`owner_id`, `name`),
  CONSTRAINT `fk_templates_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `template_exercises` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `template_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `exercise_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `position` INT NOT NULL,
  `superset` INT NULL,
  `target_sets` INT NOT NULL,
  `target_rep_min` INT NULL,
  `target_rep_max` INT NULL,
  `target_hold_seconds` INT NULL,
  `target_rest_seconds` INT NOT NULL,
  PRIMARY KEY (`id`),
  KEY `ix_template_exercises_template` (`template_id`, `position`),
  KEY `ix_template_exercises_exercise` (`exercise_id`),
  CONSTRAINT `ck_template_target` CHECK (`target_sets` BETWEEN 1 AND 20 AND ((`target_rep_min` BETWEEN 1 AND `target_rep_max` AND `target_hold_seconds` IS NULL) OR (`target_rep_min` IS NULL AND `target_rep_max` IS NULL AND `target_hold_seconds` > 0))),
  CONSTRAINT `fk_template_exercises_template` FOREIGN KEY (`template_id`) REFERENCES `workout_templates` (`id`) ON DELETE CASCADE,
  CONSTRAINT `fk_template_exercises_exercise` FOREIGN KEY (`exercise_id`) REFERENCES `exercises` (`id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- active_owner: solo una sesión en curso por usuario, aunque se abran dos a la vez.
CREATE TABLE IF NOT EXISTS `workout_sessions` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `name` VARCHAR(100) NOT NULL,
  `template_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `started_at` DATETIME(6) NOT NULL,
  `finished_at` DATETIME(6) NULL,
  `status` VARCHAR(20) NOT NULL,
  `notes` VARCHAR(2000) NULL,
  `reopen_reason` VARCHAR(300) NULL,
  `version` INT NOT NULL DEFAULT 0,
  `active_owner` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci GENERATED ALWAYS AS (IF(`status` = 'InProgress', `owner_id`, NULL)) VIRTUAL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `ux_sessions_active` (`active_owner`),
  KEY `ix_sessions_owner_date` (`owner_id`, `started_at`),
  KEY `ix_sessions_template` (`template_id`),
  CONSTRAINT `ck_sessions_status` CHECK ((`status` = 'InProgress' AND `finished_at` IS NULL) OR (`status` IN ('Completed', 'Cancelled') AND `finished_at` >= `started_at`)),
  CONSTRAINT `fk_sessions_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE,
  CONSTRAINT `fk_sessions_template` FOREIGN KEY (`template_id`) REFERENCES `workout_templates` (`id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `exercise_entries` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `session_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `exercise_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `load_type` VARCHAR(20) NOT NULL,
  `position` INT NOT NULL,
  `superset` INT NULL,
  `target_sets` INT NULL,
  `target_rep_min` INT NULL,
  `target_rep_max` INT NULL,
  `target_hold_seconds` INT NULL,
  `target_rest_seconds` INT NULL,
  `notes` VARCHAR(500) NULL,
  PRIMARY KEY (`id`),
  KEY `ix_entries_session` (`session_id`, `position`),
  KEY `ix_entries_exercise` (`exercise_id`, `session_id`),
  CONSTRAINT `fk_entries_session` FOREIGN KEY (`session_id`) REFERENCES `workout_sessions` (`id`) ON DELETE CASCADE,
  CONSTRAINT `fk_entries_exercise` FOREIGN KEY (`exercise_id`) REFERENCES `exercises` (`id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `set_entries` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `entry_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `position` INT NOT NULL,
  `type` VARCHAR(20) NOT NULL,
  `weight_value` DECIMAL(7,2) NULL,
  `weight_unit` VARCHAR(2) NULL,
  `reps` INT NULL,
  `duration_seconds` INT NULL,
  `effort_value` DECIMAL(3,1) NULL,
  `effort_scale` VARCHAR(3) NULL,
  `notes` VARCHAR(300) NULL,
  PRIMARY KEY (`id`),
  KEY `ix_sets_entry` (`entry_id`, `position`),
  CONSTRAINT `ck_sets_type` CHECK (`type` IN ('Warmup', 'Approach', 'Working', 'DropSet', 'Failure')),
  CONSTRAINT `ck_sets_measure` CHECK ((`reps` > 0 AND `duration_seconds` IS NULL) OR (`reps` IS NULL AND `duration_seconds` > 0)),
  CONSTRAINT `ck_sets_weight` CHECK ((`weight_value` IS NULL AND `weight_unit` IS NULL) OR (`weight_value` >= 0 AND `weight_unit` IN ('Kg', 'Lb'))),
  CONSTRAINT `ck_sets_effort` CHECK ((`effort_value` IS NULL AND `effort_scale` IS NULL) OR (`effort_scale` = 'Rpe' AND `effort_value` BETWEEN 1 AND 10) OR (`effort_scale` = 'Rir' AND `effort_value` BETWEEN 0 AND 5)),
  CONSTRAINT `fk_sets_entry` FOREIGN KEY (`entry_id`) REFERENCES `exercise_entries` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- ux_runs_external: la garantía última de que una actividad de Strava no se importa dos veces.
CREATE TABLE IF NOT EXISTS `running_activities` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `source` VARCHAR(10) NOT NULL,
  `external_activity_id` VARCHAR(40) CHARACTER SET ascii COLLATE ascii_bin NULL,
  `title` VARCHAR(150) NOT NULL,
  `type` VARCHAR(20) NOT NULL,
  `started_at` DATETIME(6) NOT NULL,
  `distance_m` DECIMAL(9,1) NOT NULL,
  `duration_seconds` INT NOT NULL,
  `elevation_gain_m` DECIMAL(7,1) NULL,
  `average_heart_rate` INT NULL,
  `max_heart_rate` INT NULL,
  `notes` VARCHAR(2000) NULL,
  `splits_requested` TINYINT(1) NOT NULL DEFAULT 0,
  `discarded_at` DATETIME(6) NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `ux_runs_external` (`owner_id`, `external_activity_id`),
  KEY `ix_runs_owner_date` (`owner_id`, `started_at`),
  CONSTRAINT `ck_runs_source` CHECK ((`source` = 'Manual' AND `external_activity_id` IS NULL) OR (`source` = 'Strava' AND `external_activity_id` IS NOT NULL)),
  CONSTRAINT `ck_runs_metrics` CHECK (`distance_m` > 0 AND `duration_seconds` > 0 AND (`elevation_gain_m` IS NULL OR `elevation_gain_m` >= 0)),
  CONSTRAINT `fk_runs_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `run_splits` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `activity_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `number` INT NOT NULL,
  `distance_m` DECIMAL(9,1) NOT NULL,
  `duration_seconds` INT NOT NULL,
  `average_heart_rate` INT NULL,
  PRIMARY KEY (`id`),
  KEY `ix_splits_activity` (`activity_id`, `number`),
  CONSTRAINT `ck_splits_metrics` CHECK (`distance_m` > 0 AND `duration_seconds` > 0),
  CONSTRAINT `fk_splits_activity` FOREIGN KEY (`activity_id`) REFERENCES `running_activities` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- Se deducen del historial. source_id es una sesión o una carrera, según el tipo: por eso no tiene clave foránea.
CREATE TABLE IF NOT EXISTS `personal_records` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `kind` VARCHAR(30) NOT NULL,
  `exercise_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
  `value` DECIMAL(12,2) NOT NULL,
  `previous_value` DECIMAL(12,2) NULL,
  `achieved_at` DATETIME(6) NOT NULL,
  `source_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  PRIMARY KEY (`id`),
  KEY `ix_records_owner_exercise` (`owner_id`, `exercise_id`, `kind`),
  KEY `ix_records_source` (`source_id`),
  KEY `ix_records_exercise` (`exercise_id`),
  CONSTRAINT `ck_records_value` CHECK (`value` > 0),
  CONSTRAINT `fk_records_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE,
  CONSTRAINT `fk_records_exercise` FOREIGN KEY (`exercise_id`) REFERENCES `exercises` (`id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- Los tokens se guardan cifrados con la clave maestra de la aplicación.
CREATE TABLE IF NOT EXISTS `strava_connections` (
  `id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `owner_id` CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
  `athlete_id` BIGINT NOT NULL,
  `access_token` VARCHAR(600) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `refresh_token` VARCHAR(600) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `expires_at` DATETIME(6) NOT NULL,
  `connected_at` DATETIME(6) NOT NULL,
  `last_sync_at` DATETIME(6) NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `ux_strava_owner` (`owner_id`),
  CONSTRAINT `fk_strava_owner` FOREIGN KEY (`owner_id`) REFERENCES `athlete_profiles` (`core_user_id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

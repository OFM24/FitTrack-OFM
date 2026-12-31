# FitTrack-OFM

Seguimiento de entrenamientos de gimnasio y running. API en .NET 10, MySQL 8.4 y panel en React. Se entra con [SSO-OFM](https://github.com/OFM24/SSO-OFM).

- **Gimnasio:** 50 ejercicios de catálogo y los propios, rutinas, series con peso (kg o lb), repeticiones o tiempo, RPE o RIR, tipos de serie y superseries.
- **Progreso:** volumen por semana y por músculo, 1RM estimado, récords y una propuesta de peso o repeticiones para la próxima vez.
- **Inicio animado:** el peso de tus levantamientos básicos (sentadilla, banca, peso muerto, press militar y remo) recorre su camino desde la primera sesión.
- **Running:** carreras a mano o importadas de Strava, con parciales, ritmo, zonas y mejores marcas (1 km, 5 km, 10 km y media maratón).

El modelo de dominio, el esquema de la base de datos y las capas están en [docs/diseno.md](docs/diseno.md).

## Puesta en marcha

1. Registra la aplicación en el SSO (siguiente apartado).
2. Copia `.env.example` a `.env`, rellénalo y ejecuta `docker compose up -d --build`.
3. Pon delante un proxy con HTTPS e indica su red en `FITTRACK_PROXY`.

La base de datos se crea y se actualiza sola al arrancar. `/health` comprueba también MySQL; `/health/live`, solo el proceso.

Para desarrollar sin Docker, con `ASPNETCORE_ENVIRONMENT=Development` se admite `http`:

```powershell
$env:ConnectionStrings__FitTrack = "Server=127.0.0.1;Port=3310;Database=fittrack;User ID=fittrack;Password=<contraseña>"
$env:FitTrack__MasterKey = "<openssl rand -base64 32>"
$env:FitTrack__Sso__Authority = "https://localhost:7443/"
$env:FitTrack__Sso__ClientId = "fittrack"
$env:FitTrack__Sso__ClientSecret = "<secreto>"
$env:FitTrack__Strava__Simulated = "true"
dotnet run --project src/FitTrack.Api   # http://localhost:5280
```

## Registro en el SSO

En la configuración de SSO-OFM (cambia el dominio). El secreto va fuera del repositorio:

```json
"Clientes": [
  {
    "ClientId": "fittrack", "Nombre": "FitTrack",
    "RedirectUris": [ "https://fittrack.example.com/api/sso/vuelta" ],
    "LogoutUri": "https://fittrack.example.com/api/sso/cierre",
    "InicioUri": "https://fittrack.example.com/api/sso/entrar",
    "ExigeRol": true, "Roles": [ "atleta" ]
  }
]
```

Para dar acceso a alguien: asigna FitTrack a su empresa y, en la ficha del usuario, el rol `atleta`. Al entrar en el SSO verá FitTrack en «Mis aplicaciones».

- `InicioUri`, `ExigeRol` y `Roles` necesitan una versión de SSO-OFM con el lanzador de aplicaciones. Con una anterior, crea el rol a mano en la ficha de la aplicación. FitTrack lo exige igualmente, pero la aplicación no aparecerá en el inicio del SSO.
- La sesión dura 2 horas (`FitTrack:SessionMinutes`) y se renueva pasando por el SSO. Ese es el tiempo máximo que sigue dentro quien pierde el rol. Cerrar la sesión en el SSO la cierra también aquí.
- Aquí solo se guarda el GUID del usuario en `CORE`. Su nombre, su email y sus credenciales no se copian.

## Desplegar con ZeroDeployer

[ZeroDeployer-OFM](https://github.com/OFM24/ZeroDeployer-OFM) la construye y la levanta sin cortes, y lee su configuración de [AppConfig-OFM](https://github.com/OFM24/AppConfig-OFM) en cada despliegue. Hace falta una versión de ZeroDeployer que admita `AppConfigUrl`.

1. Arranca solo la base de datos: `docker compose up -d mysql`. Crea la red `fittrack_default`.
2. En AppConfig, crea el proyecto `fittrack`, publica estos valores en `prod` y crea ahí una API key de lectura:

   | Clave | Tipo | Valor |
   | --- | --- | --- |
   | `ConnectionStrings:FitTrack` | Secreto | `Server=mysql;Database=fittrack;User ID=fittrack;Password=<contraseña>` |
   | `FitTrack:MasterKey` | Secreto | `openssl rand -base64 32` |
   | `FitTrack:PublicUrl` | Texto | `https://fittrack.example.com/` |
   | `FitTrack:Proxies` | JSON | `["172.16.0.0/12"]` |
   | `FitTrack:Sso:Authority` | Texto | `https://sso.example.com/` |
   | `FitTrack:Sso:ClientId` | Texto | `fittrack` |
   | `FitTrack:Sso:ClientSecret` | Secreto | El del cliente registrado en el SSO |
   | `FitTrack:Sso:CaCertificate` | Texto | Solo si el certificado del SSO es de una autoridad propia: el de ella, en base64 y en una línea |
   | `FitTrack:Strava:ClientId`, `FitTrack:Strava:ClientSecret` | Texto, Secreto | Opcionales |

3. Añade la aplicación a `aplicaciones.json` de ZeroDeployer, con la key en su `.env`:

   ```json
   {
     "Nombre": "fittrack", "Repositorio": "OFM24/FitTrack-OFM", "TokenGit": "${GIT_TOKEN}",
     "Dominios": [ "fittrack.example.com" ], "Redes": [ "fittrack_default" ], "SaludTimeoutSegundos": 90, "EsperarTests": true,
     "AppConfigUrl": "https://config.example.com", "AppConfigKey": "${FITTRACK_APPCONFIG_KEY}"
   }
   ```

Un cambio en AppConfig se aplica en el siguiente despliegue. Durante unos segundos conviven dos versiones con la misma base de datos: los scripts nuevos deben servir para las dos.

## Strava

1. Crea una aplicación en <https://www.strava.com/settings/api> y pon tu dominio en *Authorization Callback Domain*.
2. Define `STRAVA_CLIENT_ID` y `STRAVA_CLIENT_SECRET`.

- **Sin credenciales** la opción no aparece y el resto funciona. Con `STRAVA_SIMULATED=true` se usa una cuenta inventada con 16 carreras.
- **Repetir la importación no duplica nada.** La primera trae dos años; las siguientes releen los últimos 14 días para recoger lo que se haya corregido. Lo que borres aquí no vuelve.
- **Límites:** una aplicación nueva de Strava solo admite a su dueño; para más personas hay que pedir la ampliación. El cupo de peticiones es de toda la aplicación, así que cada sincronización pide los parciales de 30 carreras como mucho.
- **Cambio de dirección:** Strava estrena `https://api-v3.strava.com/` el 4 de enero de 2027. Se cambia con `FitTrack__Strava__ApiUrl`.
- Los tokens se guardan cifrados (AES-256-GCM) con `FITTRACK_MASTER_KEY`.

## Cómo se calcula

| Dato | Regla |
| --- | --- |
| Series efectivas | Todas menos calentamiento y aproximación. Solo ellas dan récords y propuestas |
| Volumen | Peso × repeticiones, sin el calentamiento. Se atribuye al músculo principal |
| 1RM estimado | Epley: peso × (1 + repeticiones / 30), hasta 12 repeticiones |
| Peso corporal | Solo cuenta el lastre: cambiar de peso no debe crear récords |
| Mejores marcas de running | El tramo más rápido según los parciales; sin ellos, el ritmo medio de la carrera |
| Próximo objetivo | Más repeticiones hasta el máximo del rango y después más peso, si el RPE o el RIR indican margen |

Los récords se deducen de todo el historial. Por eso siguen bien al reabrir una sesión, corregirla o apuntar una atrasada.

## Panel
Está en `web/`: React, TypeScript y Vite, con los componentes de [UI-OFM](https://github.com/OFM24/UI-OFM), que van dentro del repositorio (`web/vendor`). La imagen de Docker lo compila y lo sirve la propia API.

```bash
cd web && npm ci
npm run build   # lo deja en src/FitTrack.Api/wwwroot, que no se guarda en git
npm run dev     # con recarga al guardar; la API, aparte, en http://localhost:5280
npm test
```

En el móvil cambia la forma de entrenar: un ejercicio cada vez, números con − y +, y el botón de anotar fijo abajo (`EnCursoMovil.tsx`). Se puede instalar en la pantalla de inicio.

Los tipos salen de la API. Si la cambias, un test avisa de que el panel se ha quedado atrás:

```bash
ACTUALIZAR_CONTRATO=1 dotnet test tests/FitTrack.Api.Tests --filter El_panel_conoce_el_contrato_actual
cd web && npm run tipos-api && npm run tipos
```

## Tests

```bash
dotnet test tests/FitTrack.Tests      # dominio y arquitectura, sin nada más
dotnet test tests/FitTrack.Api.Tests  # API completa; usa Docker para MySQL 8.4
dotnet tool restore && dotnet csharpier format src tests  # formato del back; el del front, «npm run formato» en web
```

Para usar otro servidor MySQL, define `FITTRACK_TEST_MYSQL` con una cadena de conexión sin base de datos.

## Licencias

Tipografías Archivo, Nunito, JetBrains Mono y Space Grotesk (OFL, en [UI-OFM](https://github.com/OFM24/UI-OFM)) e iconos Lucide (ISC).

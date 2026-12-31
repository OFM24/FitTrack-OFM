# Paquetes propios

`Ofm24.Sso.Cliente` es la entrada con el SSO, común a todas las aplicaciones. Su código está en [SSO-OFM](https://github.com/OFM24/SSO-OFM), en `src/Sso.Cliente`. Se guarda aquí para compilar sin depender de un servidor de paquetes propio.

Para actualizarlo: sube la versión en SSO-OFM, empaquétalo con `dotnet pack src/Sso.Cliente -c Release`, deja aquí solo el `.nupkg` nuevo y cambia la versión en el `.csproj` de la API. No reutilices un número de versión: NuGet guarda copia de los que ya conoce.

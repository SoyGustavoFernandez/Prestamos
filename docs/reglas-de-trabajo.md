# Reglas de trabajo comunes a todos los agentes

- Fuente de verdad: `docs/01-especificacion-funcional.md` (RN-xx, HU-xx), `docs/02-modelo-de-dominio.md`, `docs/03-arquitectura-y-stack.md`. Nunca contradecir una RN-xx.
- Decisiones no especificadas: decidir lo más coherente y registrarlo en `docs/decisiones.md` (fecha, decisión, alternativas, motivo). No preguntar al usuario.
- Documentos en español; código en inglés (se permiten nombres de dominio en español: Prestamo, Cuota, Pago).
- No instalar software global ni cambiar la configuración del sistema. Solo dependencias locales (NuGet, npm, `dotnet tool` local).
- No hacer push, no publicar, no tocar Azure, no usar servicios ni librerías de pago (MediatR >= 13 y FluentAssertions >= 8 tienen licencia comercial).
- No detener, borrar ni modificar contenedores, procesos, volúmenes o archivos que no pertenezcan a este repositorio. Hay contenedores ajenos usando los puertos 1433, 5080, 8080, 1025 y 8025.
- Puertos del proyecto: web 4280, api 5180, SQL Server 14333, Azurite 10000-10002. Proyecto de compose: `prestamos`.
- Datos siempre ficticios.
- No hacer commits: los hace el orquestador. Entregar compilando y con las pruebas en verde, e informar qué se verificó y qué no.
- Los comandos lentos se dividen en partes independientes y se ejecutan en paralelo cuando no haya riesgo.

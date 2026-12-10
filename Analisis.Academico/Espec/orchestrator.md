# Orquestador SDD de Análisis Académico

El orquestador convierte necesidades académicas en especificaciones verificables antes de descomponerlas en tareas. El destino es un **monolito modular en C# y ASP.NET Core MVC sobre .NET 9.0**, con Clean Architecture en bibliotecas reutilizables, comunicación en proceso y un único despliegue. Las APIs de aplicación y los microservicios quedan fuera del alcance actual.

## Flujo por requisito

1. Registrar en [requirements.md](requirements.md) quién necesita qué resultado, con qué datos y bajo qué restricciones. Identificar incógnitas y acordar criterios observables con el responsable funcional.
2. Contrastar términos, reglas y límites con [domain.md](domain.md). Identificar el módulo propietario y los contratos internos afectados. Si falta una definición que cambia el resultado, mantener el requisito en borrador.
3. Diseñar el caso de uso según [architecture.md](architecture.md). Consultar [frontend.md](frontend.md) para pantallas y [data-skills.md](data-skills.md) para persistencia. Registrar las decisiones con su motivo e impacto en la especificación correspondiente.
4. Planificar tareas con ID, requisito, criterio de aceptación, responsable, dependencias y prueba prevista. Para cambios de estado describir autorización, consistencia y comportamiento ante reintentos.
5. Implementar cuando se solicite y verificar mediante [testing.md](testing.md). Vincular requisito → criterio → tarea → prueba → evidencia. Registrar el comando, resultado y cualquier limitación de entorno.
6. Cerrar el requisito cuando todos los criterios acordados tengan evidencia satisfactoria. Si cambia un criterio, actualizar primero la especificación y revisar sus tareas y pruebas vinculadas.

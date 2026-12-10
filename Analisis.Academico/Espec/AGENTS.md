# Guía del repositorio

## Estructura y arquitectura

`Analisis.Academico.sln` contiene un proyecto ASP.NET Core MVC para `net9.0`. En `Analisis.Academico/`, `Program.cs` configura servicios y rutas, `Controllers/` atiende solicitudes, `Models/` contiene los modelos de presentación y `Views/` reúne las vistas Razor. Edita los estilos en `wwwroot/css/` y los scripts en `wwwroot/js/`. Las bibliotecas de terceros están en `wwwroot/lib/`.

Desarrolla cada capacidad académica como un módulo del monolito. Organiza las bibliotecas reutilizables según Clean Architecture. Coloca las reglas de negocio en Domain, los casos de uso y sus puertos en Application, y los adaptadores de persistencia en Infrastructure. Registra los adaptadores en `Program.cs`. Los módulos se comunican mediante contratos de aplicación dentro del mismo proceso y se despliegan juntos. Las API HTTP y los microservicios quedan fuera del alcance actual.

## Desarrollo guiado por especificaciones

Consulta el [orquestador](orchestrator.md). Registra el actor, el resultado esperado y los criterios de aceptación en [requisitos](requirements.md). Antes de implementar un indicador, acuerda la población, la fórmula y el redondeo, y compruébalos con un ejemplo resuelto. Vincula cada tarea y prueba con su requisito y criterio.

## Compilación y ejecución

Ejecuta estos comandos desde la raíz de la solución con el SDK de .NET 9.

- `dotnet build Analisis.Academico.sln` restaura dependencias y compila la solución.
- `dotnet watch --project Analisis.Academico/Analisis.Academico.csproj run` inicia la aplicación MVC con recarga en caliente.
- `dotnet test Analisis.Academico.sln` ejecutará las pruebas cuando se incorporen sus proyectos a la solución.

## Estilo de C#

Usa cuatro espacios de sangría y llaves en líneas separadas. Emplea PascalCase para tipos y miembros públicos, camelCase para parámetros y variables locales, y `_camelCase` para campos privados. Conserva las anotaciones de nulabilidad. Verifica el formato con `dotnet format Analisis.Academico.sln --verify-no-changes`.

## Pruebas

Quedan pendientes los proyectos de prueba, el framework y el umbral de cobertura. Sigue la [estrategia de pruebas](testing.md) para pruebas unitarias, de integración, de extremo a extremo en navegador y de seguridad. Usa datos sintéticos y nombres que describan el comportamiento, como `CalcularIndicador_PeriodoVacio_DevuelveResultadoEsperado`. Registra los resultados esperados y observados por criterio.

## Commits y solicitudes de cambio

Usa asuntos breves en español, como `Agregar archivos de proyecto.`, y dedica cada commit a un cambio. En cada solicitud, enlaza el requisito o la incidencia, identifica los módulos afectados e indica los comandos de verificación y sus resultados. Adjunta capturas cuando cambie el aspecto de una vista Razor.

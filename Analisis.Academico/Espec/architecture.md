# Arquitectura de Análisis Académico

## Decisión de arquitectura

Construir un **monolito modular** en C# con Clean Architecture sobre .NET 9.0 (net9.0). La solución parte de un host ASP.NET Core MVC con vistas Razor. El host y las bibliotecas se publican como una unidad. La interfaz llama a los casos de uso dentro del mismo proceso. El alcance actual excluye APIs de aplicación, Minimal APIs, microservicios y llamadas HTTP entre módulos.

## Bibliotecas y dependencias

Delimitar cada módulo por una capacidad académica acordada en [domain.md](domain.md). Usar bibliotecas de clases reutilizables para que las reglas puedan ejecutarse desde el host MVC y las pruebas. La siguiente distribución es el diseño objetivo.

| Componente | Responsabilidad | Dependencias permitidas |
| --- | --- | --- |
| Módulo.Domain | Entidades, objetos de valor e invariantes | Biblioteca estándar y tipos de dominio propios |
| Módulo.Application | Casos de uso, resultados y puertos de entrada y salida | Domain y contratos públicos necesarios |
| Módulo.Infrastructure | Adaptadores de persistencia y servicios técnicos | Application y Domain |
| Host MVC | Controladores, modelos de vista, Razor y composición por inyección de dependencias | Application y registro de Infrastructure en el arranque |

Los controladores invocan puertos de aplicación. Las implementaciones técnicas se conectan en Program.cs. Mantener ASP.NET, EF Core y los modelos de vista fuera de Domain y Application. Extraer utilidades compartidas cuando exista una necesidad común demostrada y un contrato estable.

## Límites entre módulos

Cada módulo es dueño de sus datos y de las reglas que los modifican. Otro módulo obtiene información mediante un contrato público de aplicación con entradas y resultados explícitos. Impedir ciclos, acceso al contexto de persistencia ajeno y exposición de entidades persistentes entre módulos. Una misma base física puede alojar varios módulos. La especificación de cada operación identifica el límite transaccional y qué ocurre si falla una escritura.

## Escalabilidad y operación

- **Vertical.** Medir latencia, consumo de CPU, memoria y coste de consultas con volúmenes representativos. Corregir el cuello de botella y repetir la medición antes de dimensionar la instancia.
- **Horizontal.** Ejecutar réplicas idénticas del host tras un balanceador. Guardar el estado duradero en almacenamiento compartido. Si se usan cookies o tokens antifalsificación, compartir y proteger el anillo de claves de Data Protection y usar el mismo nombre de aplicación en todas las réplicas.
- Si se incorporan archivos persistentes, usar almacenamiento accesible desde cualquier réplica. Coordinar migraciones y tareas programadas para evitar ejecuciones duplicadas. Verificar el cambio de réplica según [testing.md](testing.md).

El proveedor de datos, la infraestructura de despliegue y las bibliotecas adicionales se decidirán cuando un requisito justifique su uso.

# Dominio de Análisis Académico

El proyecto analizará información académica. Los actores, las fuentes de datos, los indicadores y los límites funcionales concretos están pendientes de levantamiento. La arquitectura por módulos permite acordar estos límites a medida que se especifican los casos de uso.

## Cómo incorporar una capacidad

1. Partir de un [requisito acordado](requirements.md). Registrar el término utilizado por el responsable académico, su definición y un ejemplo. Resolver sinónimos antes de crear tipos distintos.
2. Identificar qué información origina la operación, quién puede consultarla o cambiarla, cuál es su fuente autorizada y qué módulo conserva su integridad.
3. Para un cálculo, documentar población, periodo, unidad y reglas para datos faltantes o duplicados. Especificar fórmula, precisión y redondeo cuando correspondan. Registrar al menos un resultado de referencia.
4. Expresar cada regla con un identificador y vincularla al criterio y a su prueba. Definir agregados, objetos de valor y transacciones a partir de esas invariantes.

| Término o regla | Definición acordada | Módulo propietario | Requisito y criterio | Ejemplo verificable |
| --- | --- | --- | --- | --- |
| Por completar en el primer caso de uso | Pendiente | Pendiente | Pendiente | Pendiente |

## Reglas ilustrativas de CU-00

La población de referencia del perfil son las inscripciones al inicio del cuatrimestre seleccionado. Cada fila ficticia representa una inscripción distinta. La muestra supone que quienes carecen de baja concluyeron y disponen de calificaciones finales. Una calificación menor que 6 sobre 10 se considera no acreditada en la demostración. La no continuidad se cuenta entre quienes concluyeron y tienen un motivo registrado después del corte de reinscripción.

El aprovechamiento es la media aritmética por asignatura o grupo sobre las calificaciones de quienes concluyeron, redondeada a un decimal (mitades hacia arriba). En Administración, ocho calificaciones suman 61 y la media ilustrativa es 7.6. Estas definiciones solo rigen los datos de demostración; las reglas institucionales se acordarán al revisar la fuente real.

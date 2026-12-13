# Requisitos de Análisis Académico

## Alcance inicial

La primera propuesta describe un dashboard ejecutivo por programa y cuatrimestre dentro del monolito MVC. El CU-00 permite validar su lectura con datos sintéticos mientras se confirma la fuente institucional.

## Ficha reutilizable

| Campo | Contenido esperado |
| --- | --- |
| REQ-… y estado | Identificador estable, título y estado (borrador, acordado, en desarrollo o verificado) |
| Actor y objetivo | Quién realiza la operación y qué decisión o resultado necesita |
| Alcance y datos | Módulo propietario, fuente, entradas, permisos y salidas |
| Reglas | Invariantes, casos límite y definiciones vinculadas a [domain.md](domain.md) |
| CA-… | Dado un contexto y una entrada, cuando ocurre una acción, entonces se observa un resultado preciso |
| Verificación | Tareas, pruebas y evidencia por criterio, según [testing.md](testing.md) |
| Pendientes | Preguntas abiertas, responsable de resolverlas y decisiones acordadas |

Registrar criterios para el recorrido principal y para las condiciones de error relevantes. Cuando el resultado sea un indicador, incluir un conjunto pequeño de datos de ejemplo y el valor esperado calculado de forma independiente.

## CU-00 · Consultar el panorama académico por programa y cuatrimestre

**Estado:** prototipo implementado y probado con la fuente sintética. Pendiente de validación funcional por Dirección. **Actor propuesto:** integrante de la alta dirección académica. **Objetivo:** identificar en qué programa, grupo o asignatura conviene profundizar al revisar la trayectoria y el aprovechamiento estudiantil.

**Precondición y entradas.** Para la propuesta se utilizará un conjunto sintético identificado como demostración, con al menos dos programas, un cuatrimestre y una fecha de corte. Para datos institucionales, Excel es la fuente probable. Quedan por confirmar la estructura del libro, la granularidad, el medio de entrega, la frecuencia de actualización y el alcance de acceso del actor. Esta fase prescinde de base de datos y de carga de archivos por el usuario.

**Flujo principal.** Dirección abre el tablero, selecciona programa y cuatrimestre, consulta la fuente y el corte, revisa los indicadores de trayectoria y explora los motivos, el perfil y el aprovechamiento. Al cambiar un filtro, todos los bloques reflejan la misma selección. El resultado es una vista agregada con cifras y distribuciones interpretables sin consultar registros personales.

| Bloque | Contenido propuesto |
| --- | --- |
| Trayectoria | Iniciaron, concluyeron, acreditaron el 100 %, no acreditaron una o dos asignaturas, bajas y no continuidad. Mostrar total y desglose por mujeres y hombres. Presentar las causas de baja y motivos de no continuidad por separado con sus desgloses. |
| Perfil | Estado y municipio de origen. Edad, año de egreso del bachillerato, tipo de bachillerato (público o particular) y trabaja/no trabaja, con desglose por mujeres y hombres. Indicar la población de referencia. |
| Aprovechamiento | Resultado por asignatura y resultado general por grupo, con unidad, población y regla de cálculo visibles. La fórmula institucional y su ponderación quedan pendientes. |

**Reglas pendientes para datos reales.** Acordar con el responsable académico qué inscripción cuenta como inicio, qué acredita conclusión, cómo tratar tres o más materias no acreditadas y evaluaciones pendientes, qué población se perfila y a qué fecha se calcula la edad. Para continuidad, definir elegibilidad, egreso y corte de reinscripción. Las categorías de trayectoria pueden solaparse. No sumar las tarjetas como si fueran una partición del alumnado.

### Criterios de aceptación del prototipo

| ID | Escenario y resultado observable |
| --- | --- |
| CA-00-01 | Con datos sintéticos de A (12 mujeres y 8 hombres que iniciaron) y B (5 y 4) en el mismo cuatrimestre, seleccionar A muestra 20 y seleccionar B muestra 9, con sus respectivos desgloses. En ambos casos, cada bloque corresponde al filtro y el encabezado identifica demostración y corte. |
| CA-00-02 | Para la selección activa se pueden consultar todas las medidas y desgloses de los tres bloques. Los motivos de baja y de no continuidad se distinguen. El valor de cada gráfica puede leerse también en una tabla o resumen accesible. |
| CA-00-03 | Un conteo medido de cero se muestra como 0, un valor ausente como «Sin dato» y un periodo de reinscripción abierto como «Pendiente de corte». Una selección sin registros muestra un estado vacío; una fuente ilegible muestra un error. |
| CA-00-04 | Las tarjetas, los esqueletos de carga, el realce del borde, los temas y los recursos locales cumplen la [guía de diseño](ui-design.md) en escritorio y móvil. Cargar o cambiar tema mantiene los filtros. |
| CA-00-05 | El prototipo funciona con la muestra sintética sin conexión a una base de datos. Cualquier valor o fórmula ilustrativa de aprovechamiento está identificado como ejemplo. |

### Secuencia SDD para construirlo

| Tarea | Responsable propuesto | Dependencia y evidencia |
| --- | --- | --- |
| T-00-01 · Acordar la lectura ejecutiva | Dirección académica | Revisar CU-00 y la guía visual. Acordar qué decisión apoya cada bloque y registrar ajustes a CA-00-01–05. |
| T-00-02 · Preparar la muestra | Analista académico | Con el alcance acordado, documentar entradas y resultados esperados por programa. Incluir ceros, ausencias y cortes pendientes para CA-00-01–03 y 05. |
| T-00-03 · Construir el prototipo cuando se autorice | Desarrollo MVC | Usar la muestra mediante un lector en memoria y presentar el resultado en Razor dentro del monolito. Implementar filtros, estados y temas para CA-00-01–05. |
| T-00-04 · Verificar y revisar con dirección | Desarrollo, pruebas y dirección | Comparar cifras con la muestra, ejecutar pruebas de cálculo, integración MVC y navegador, y verificar que el HTML solo expone agregados. Registrar entorno, resultado y evidencia por criterio según [testing.md](testing.md). |
| T-00-05 · Especificar la fuente institucional | Responsable de datos y analista | Cuando llegue una muestra anonimizada, identificar hojas, columnas, claves, duplicados y cortes. Validar reglas y permisos en [domain.md](domain.md) y en el caso de uso de datos reales antes de conectar un lector Excel al mismo contrato. |

### Evidencia de implementación · CU-00

La página inicial del host MVC ejecuta ConsultarPanorama con FuenteDemostracion. La selección viaja en la URL. Domain contiene la inscripción y sus notas, Application agrega la cohorte e Infrastructure suministra las muestras. El HTML presenta agregados y carga los recursos visuales locales.

| Criterio | Verificación del prototipo |
| --- | --- |
| CA-00-01 | Pruebas xUnit y recorrido Chrome con el formulario real. Mayo–agosto de 2026 pasa de 20 en Ingeniería en Sistemas (12 mujeres, 8 hombres) a 9 en Gestión Empresarial (5 y 4). |
| CA-00-02 | Pruebas de totales de perfil, bajas, continuidad y media académica. En navegador, seleccionar Origen y Puebla muestra sus municipios. Las tablas de asignaturas y grupos permiten consultar las cifras de las barras. |
| CA-00-03 | Gestión tiene cero casos de no continuidad en el periodo cerrado. La muestra contiene una condición laboral sin dato; Sistemas tiene corte abierto en septiembre–diciembre. Gestión en ese periodo muestra «Sin registros». Una fuente ilegible inyectada en la prueba MVC devuelve 503 con un mensaje público. |
| CA-00-04 | Recorrido en Chrome con cambio de tema, persistencia tras nueva selección, fuente local y ausencia de desbordamiento horizontal a 360 px. Las tarjetas aplican realce CSS y el envío del formulario activa los esqueletos durante la navegación. |
| CA-00-05 | La fuente en memoria alimenta la vista inicial y las cuatro combinaciones de filtros sin servicios externos. El promedio se identifica como ilustrativo en la pantalla. |

Repetir las pruebas con `dotnet test Analisis.Academico.sln -c Release`. Para la revisión en navegador, iniciar el perfil HTTP del proyecto web, cambiar entre los dos programas, explorar dimensiones, alternar tema y probar ambos programas en el segundo cuatrimestre.

## CU-01 · Importar matrícula desde Excel a MongoDB Atlas

Implementado en la rama ux-dev. El operador recibe y valida el libro completo, revisa los resultados y confirma el guardado del lote. Consultar el [flujo MVC, mapeo, validaciones y criterios de aceptación](CU-01-carga-matricula.md). La selección institucional de los 130 alumnos queda pendiente.

## CU-02 · Consultar promedios por bachillerato

Dirección académica consulta el promedio de egreso por escuela de procedencia y periodo en la vista Manager. La gráfica de barras verticales y la tabla comparten orden descendente, valores y población. Véanse el [contrato del indicador y los criterios CA-02-01 a CA-02-05](CU-02-manager-bachilleratos.md).

CU-02 limita sus resultados a las cuatro carreras enumeradas en la especificación. El perfil del plantel muestra seis indicadores y la tabla destaca sus extremos globales.

## CU-03 · Ranking de bachilleratos por promedio ajustado de ingreso

**Implementado con validación institucional pendiente.** En Bachilleratos, «Ver ranking» abre la acción GET `rankin` de `BahilleratosManagerController` y la vista `rankin.cshtml`. Se conservan el diseño de Manager, el orden de presentación, los filtros compatibles y la navegación de regreso. Dirección académica compara los bachilleratos de procedencia por periodo dentro de las cuatro carreras autorizadas de Manager, juntas o por separado. El filtro se obtiene de `programas_educativos`. El corte inicial es septiembre a diciembre de 2026. MongoDB Atlas es la única fuente obligatoria para filtros, equivalencias, indicadores y gráficas de CU-03. Si Atlas falla, se informa el error sin recurrir a otra fuente. El cálculo ajusta por sexo y tamaño de muestra. La tabla compara posiciones brutas y ajustadas para planteles con al menos 10 alumnos válidos. El informe incluye muestras insuficientes, equivalencias paginadas en servidor de diez en diez, una ficha modal con siete indicadores dinámicos y tres gráficas. Consultar [Ranking, ejemplo resuelto y criterios CA-03-01 a CA-03-15](CU-03-ranking.md).

## CU-04 · Academico-Familiar

**Implementado con validación institucional pendiente.** Dirección académica analiza la frecuencia de promedios bajos y altos de bachillerato según progenitores registrados e ingreso familiar, ajustando por sexo y carrera en los alumnos de nuevo ingreso de las cuatro carreras autorizadas. En Manager, «Academico-Familiar» abre la acción GET `EstudioAcademico` de `BahilleratosManagerController` y la vista `estudio.cshtml`. El informe usa exclusivamente Atlas, tarjetas de superficie con esqueletos de carga, tablas accesibles y tres gráficas. Se reconocen los 14 rangos de ingreso observados en Atlas. Sin definición institucional de nuevo ingreso se identifica el análisis del periodo como preliminar. Consultar [contrato estadístico, documentación de métodos y criterios CA-04-01 a CA-04-13](CU-04-academico-familiar.md).

## CU-05 · analitica de bachilleratos de procedencia

**Implementado. Equivalencias sujetas a revisión.** Dirección académica consulta qué planteles aportan más alumnos y cuáles presentan los promedios de ingreso más altos y más bajos. Desde Manager, «analitica» junto a «Ver ranking» abre la acción GET `analitica` de `BahilleratosManagerController` y la vista `analitica.cshtml`. La pantalla usa Atlas, las cuatro carreras autorizadas, tres bloques de resultados y descarga completa. El volumen incluye a los alumnos sin nota válida. Los rankings de medias requieren diez notas válidas en conjunto o cinco por carrera con aviso referencial. Las otras modalidades se presentan aparte. Consultar [contrato, ejemplo y criterios CA-05-01 a CA-05-15](CU-05-analitica.md).

## CU-06 · Registro, autenticación y autorización

**REQ-06 · Implementado en modo opcional.** El personal institucional solicita una cuenta con foto y accede a SAMMVS según sus permisos. El sistema protege la contraseña mediante hash con salt individual, bloquea el acceso durante diez minutos al quinto fallo consecutivo y avisa al titular. El módulo de Seguridad conserva las cuentas en MongoDB Atlas y aplica los permisos en el servidor. Véanse la [especificación, tareas y criterios CA-06-01 a CA-06-15](CU-06-seguridad-usuarios.md) y el [validador aplicado para usuarios](CU-06-usuarios.validator.json). El inicio permanece en Panorama y los módulos académicos siguen abiertos por decisión funcional. La administración de cuentas exige autorización. Consultar la [guía de operación](CU-06-operacion.md) antes de habilitar altas institucionales.

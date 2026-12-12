# CU-03 · Ranking

**Promedio ajustado de ingreso por bachillerato de procedencia**

**Estado** — Implementado y probado con datos sintéticos. Pendiente de conciliación institucional. **Actor** — Dirección académica. **Módulo** — Bachilleratos.

Dirección académica busca identificar qué planteles aportan estudiantes con mejores promedios de bachillerato. Un solo 10 puede colocar primero a un plantel pequeño. También puede favorecer a un plantel la composición por sexo de su matrícula. El indicador descuenta la diferencia media por sexo y acerca las estimaciones de muestras pequeñas a la media general. El tamaño sigue influyendo en la precisión y en el grado de ajuste. La posición describe esta cohorte y por sí sola no demuestra la calidad educativa del plantel.

## Entrada desde Bachilleratos y contrato MVC

En el encabezado de [Manager.cshtml](../Views/BahilleratosManager/Manager.cshtml), junto a «Bachilleratos de procedencia», incluir un enlace visible **Ver ranking**. Debe funcionar con teclado y sin JavaScript, incluso si la consulta está vacía. Abrir en la misma pestaña y dentro de la misma sección de SAMMVS, manteniendo **Bachilleratos** activo. En el encabezado de destino incluir **Volver a Bachilleratos**.

| Elemento | Contrato |
| --- | --- |
| Controlador | Reutilizar [BahilleratosManagerController](../Controllers/BahilleratosManagerController.cs). Conservar la grafía registrada en el proyecto y la acción `Manager` existente. Ambas consultas pertenecen al mismo módulo y comparten navegación. |
| Acción | `[HttpGet] public async Task<IActionResult> rankin(string? periodo, string? carrera, string? plantel, int pagina = 1, int? paginaEquivalencias = null, CancellationToken ct = default)`. Mantener el nombre literal `rankin` en minúsculas. El GET es de solo lectura. |
| Enlace y ruta | Usar los Tag Helpers `asp-controller="BahilleratosManager"` y `asp-action="rankin"` con los valores de ruta aplicables. Ejemplo de acceso directo — `GET /BahilleratosManager/rankin?periodo=2026-3`. |
| Vista | `Analisis.Academico/Views/BahilleratosManager/rankin.cshtml`, con `_PanoramaLayout`, título «Ranking de bachilleratos · SAMMVS» y modelo propio `RankinViewModel`. El controlador valida los parámetros, delega en Application y devuelve `View("rankin", modelo)`. |

### Continuidad de los filtros

- Al entrar desde Manager, transmitir el periodo y la carrera individual seleccionada por nombre. Resolverla en Atlas antes de filtrar por identificador. Ambas vistas comparten las cuatro carreras autorizadas. Sin selección individual, incluir solo sus identificadores presentes en Atlas. Al entrar directamente sin periodo, elegir el más reciente disponible como en Manager.
- Si hay un plantel seleccionado, resolver su identificador de Manager por nombre y ubicación de origen y aplicar la equivalencia vigente. Localizar el plantel canónico en su página o en «Muestra insuficiente». Si la correspondencia falta o es ambigua, avisar y dejar el selector sin plantel. Nunca elegir por similitud del nombre.
- Iniciar en la página 1 salvo al localizar un plantel. Al aplicar otro periodo o carrera, limpiar la selección de plantel y reiniciar la paginación. Validar las opciones dependientes del nuevo periodo. Mantener los filtros activos en la URL, la paginación y «Reintentar».
- Al volver, conservar el periodo y los filtros compatibles con Manager. Transferir solo un plantel que se pueda resolver de forma unívoca en el alcance de destino. El botón Atrás del navegador debe recuperar la consulta anterior sin dejar activa la carga.

## Fuente obligatoria y recorrido

**MongoDB Atlas es la única fuente de datos de CU-03.** Consultar la base institucional `uttt_mixto_vs` mediante la configuración de la aplicación. Obtener de sus colecciones los filtros, la población, las variantes de plantel, las incidencias y todos los valores del informe. Queda prohibido completar o sustituir datos con fuentes externas, incluso ante errores de conexión. La consulta funciona independientemente de CU-01.

1. En Bachilleratos → Ranking, seleccionar el periodo obligatorio entre los valores distintos y no vacíos de `alumnos.periodoEscolar`. Para septiembre a diciembre de 2026, seleccionar `2026-3` si existe. Si falta, indicarlo sin sustituirlo silenciosamente por otro periodo.
2. Cargar el selector desde `programas_educativos.programaEducativo` en Atlas, con la misma lista de autorización que [Manager](CU-02-manager-bachilleratos.md). Mostrar una opción por nombre encontrado, sin distinguir mayúsculas y respetando acentos. Resolver todos sus identificadores BSON. La opción conjunta incluye únicamente los programas autorizados presentes en el catálogo.
   - INGENIERÍA EN TECNOLOGÍAS DE LA INFORMACIÓN E INNOVACIÓN DIGITAL
   - LICENCIATURA EN ADMINISTRACIÓN
   - LICENCIATURA EN CONTADURÍA
   - LICENCIATURA EN NEGOCIOS Y MERCADOTECNIA
3. Mostrar el periodo, la carrera, el resumen de calidad y la tabla de equivalencias. Identificar el informe como preliminar mientras haya casos dudosos. Al cambiar de periodo, carrera o versión de equivalencias, invalidar el resultado y recalcular la población, los parámetros, las posiciones y las tres gráficas.
4. Permitir localizar una escuela por nombre, municipio, estado o país entre los planteles del resultado. Esta búsqueda solo destaca o localiza planteles y conserva la población, las posiciones y el top 15 de la consulta.

## Colecciones y relaciones

| Colección | Campos y uso |
| --- | --- |
| `alumnos` | Partir de un documento por alumno. Filtrar por `periodoEscolar` y siempre por `programaEducativoId`. Usar `_id` para el enlace, `matricula` para duplicados y `sexo` para el ajuste. |
| `programas_educativos` | Resolver `alumnos.programaEducativoId → programas_educativos._id`. Mostrar `programaEducativo` como etiqueta. Validar la selección en servidor contra las opciones del periodo. |
| `datos_bachillerato` | Enlazar `alumnos._id → datos_bachillerato.alumnoId`. Obtener `promedioGeneral` y `especialidadBachilleratoId`. |
| `especialidades_bachillerato` | Enlazar `datos_bachillerato.especialidadBachilleratoId → especialidades_bachillerato._id`. Leer `escuela`, `municipio`, `estado` y `pais`. Una especialidad identifica una referencia del catálogo y varias pueden corresponder al mismo plantel. |

Aplicar `$match` antes de los enlaces de bachillerato. Conservar los tipos BSON de las claves en `$lookup`. Comprobar la cardinalidad antes de expandir resultados para evitar duplicar alumnos o perder incidencias. Antes de identificar duplicados, excluir programas ajenos y referencias ausentes o inválidas. No participan en el total, las incidencias ni las equivalencias. Aplicar la carrera individual después de detectar duplicados en el conjunto autorizado. Rechazar con HTTP 400 carreras ajenas o ausentes del catálogo. Si no hay coincidencias, la consulta conjunta queda vacía.

## Población y control de calidad

| Paso | Regla |
| --- | --- |
| Identidad | Detectar duplicados de `alumnos.matricula` en el periodo, conservando los ceros iniciales. Propuesta para revisión funcional — excluir documentos sin clave y todos los de una matrícula repetida. Identificar las repeticiones antes de separar por carrera para que un filtro no oculte conflictos. |
| Antecedente | Exigir exactamente un documento en `datos_bachillerato` por alumno. Distinguir ausencia de multiplicidad. Excluir ambos casos sin seleccionar arbitrariamente el primero. |
| Nota | Admitir valores BSON numéricos finitos o texto decimal simple con punto o coma tras recortar espacios y convertir de forma segura. Exigir `0 < promedioGeneral ≤ 10`. Excluir ausentes, nulos, vacíos, valores fuera de escala y textos mal formados como «7..2» y «9..1». Una conversión fallida genera una incidencia y permite continuar con los demás alumnos. |
| Sexo | Recortar espacios y pasar a mayúsculas. Admitir HOMBRE y MUJER. Contar «Otro», vacíos y valores desconocidos por separado. Excluirlos de la población común de comparación. |
| Escuela | Exigir una referencia válida a una especialidad con nombre de escuela utilizable. Registrar referencias rotas y nombres vacíos por separado. Resolver la identidad del plantel antes de contar alumnos. |

Contar documentos de `alumnos` tras aplicar periodo y carrera y antes de los enlaces de bachillerato. Registrar incidencias por regla y asignar a cada documento excluido el primer motivo aplicable en el orden anterior. Comprobar que `documentos seleccionados = documentos excluidos únicos + Σ nⱼ`. Calcular dinámicamente el número de variantes, las exclusiones y la diferencia entre medias por sexo cuando ambos grupos estén presentes.

## Identidad de los bachilleratos

- Usar como variante el nombre original de `especialidades_bachillerato` junto con municipio, estado y país. Normalizar los cuatro campos para comparar en mayúsculas, sin acentos, sustituyendo signos por espacios y compactando espacios. Agrupar especialidades de un mismo plantel y ubicación. Mantener separadas localidades distintas. Si falta ubicación y hay ambigüedad, enviar a revisión.
- Reconocer siglas con puntos o espacios y prefijos como «Núm.». Para CETIS, CBTIS y CONALEP con número inequívoco y misma ubicación, usar la familia y el número sin ceros iniciales. «C.E.T.I.S. Núm. 091» y «CETIS 91» se agrupan en «CETIS 91». «CBTIS 91» permanece separado.
- Generar desde Atlas una tabla por variante con nombre original, ubicación, frecuencia de alumnos válidos, forma normalizada, plantel propuesto, regla aplicada, estado y plantel definitivo. Permitir confirmar, corregir o mantener separadas las propuestas. «Preparatoria Oficial Núm. 80» y «Núm. 080» requieren validación manual.
- Vincular cada variante y ubicación a un único plantel por versión. Conservar las decisiones aprobadas exclusivamente en Atlas en `equivalencias_ranking`. La revisión solo podrá escribir en esa colección y nunca modificará los cuatro catálogos y registros académicos de origen.

## Contrato estadístico

Sea P el conjunto de alumnos admitidos, incluidos los de planteles pequeños. Cada alumno aporta una nota xᵢ con peso uno. Usar P para las medias, las varianzas individuales, el promedio bruto y el conteo que determina la elegibilidad. Esta población común permite comparar posiciones sobre los mismos alumnos.

| Paso | Cálculo |
| --- | --- |
| 1. Referencias | μ = media de todas las notas de P. Para cada sexo presente, μₛ = media de sus notas. Residuo individual rᵢ = xᵢ − μₛ₍ᵢ₎. |
| 2. Plantel j | nⱼ = cantidad de alumnos de j. Bruto gⱼ = Σ xᵢ / nⱼ. Residuo medio r̄ⱼ = Σ rᵢ / nⱼ. Ambas sumas recorren solo j. |
| 3. Varianzas | σ² = Var(rᵢ) sobre P. Definir S como los planteles con nⱼ ≥ 5. Estimar τ² = Var en S de las medias r̄ⱼ − σ² × media en S de (1/nⱼ). Cada escuela de S pesa una vez en ambos términos. |
| 4. Factor | Bⱼ = τ² / (τ² + σ²/nⱼ). Con varianzas positivas, un nⱼ menor implica mayor acercamiento a μ. |
| 5. Promedio ajustado | Aⱼ = μ + Bⱼ × r̄ⱼ. |
| 6. Incertidumbre | Margen mⱼ = 1.96 × √(Bⱼ × σ² / nⱼ). Intervalo aproximado del 95 % = [Aⱼ − mⱼ, Aⱼ + mⱼ]. Conservar ambos límites sin recorte. |

Recalcular todos los parámetros en cada ejecución a partir de la población seleccionada en Atlas. La ficha muestra los conteos y las medias. Las varianzas y los motivos de exclusión se consultan aparte. La versión acompaña a la tabla de equivalencias.

**Convenciones propuestas para validación**

- Usar varianzas muestrales con divisor k − 1 para k observaciones. Si hay menos de dos planteles en S, mostrar «Datos insuficientes para estimar el ajuste» y conservar el diagnóstico y los brutos disponibles.
- Si τ² estimada es negativa, registrar el valor original y usar cero. Con τ² = 0 tomar Bⱼ = 0 incluso si σ² = 0. Informar que el modelo no distingue diferencias entre escuelas y que el margen nulo resulta de esta convención.
- Calcular sin redondeos intermedios. Presentar promedios y límites con dos decimales, parámetros con al menos tres y mitades alejándose de cero. Ordenar por valores completos.

## Informe

### Flujo visual compartido con Manager

Tomar [Manager.cshtml](../Views/BahilleratosManager/Manager.cshtml) como referencia de estructura, estilos e interacción. Reutilizar sus clases y extraer componentes comunes cuando corresponda. Mantener este orden de lectura.

1. **Encabezado** (`heading`). Mostrar «Dirección académica», «Ranking de bachilleratos», el periodo, el alcance de carrera y el enlace de retorno.
2. **Filtros** (`surface filters`). Formulario GET dirigido a `rankin` con «Periodo escolar», «Carrera», «Bachillerato» (escuela y ubicación) y «Aplicar filtros». Conservar las opciones seleccionadas al renderizar. Mostrar debajo el conteo de planteles elegibles, planteles con muestra insuficiente y matrículas excluidas.
3. **Perfil del bachillerato** (`manager-indicadores`). Mostrar nombre, ubicación y seis tarjetas `surface metric manager-card` para alumnos válidos, promedio bruto, promedio ajustado, intervalo del 95 %, posición ajustada y cambio de posición. Usar el plantel seleccionado o el primero de la página visible. Para una muestra insuficiente indicar ese estado y «Sin posición» en los puestos y cambios. Si no se puede estimar el ajuste, mostrar «Sin dato» en las métricas afectadas.
4. **Gráficas**. Presentar las tres gráficas descritas abajo en paneles `surface panel manager-card`, cada uno con título, descripción y región accesible. Alimentarlas con los agregados completos de la consulta. El script actual de Manager lee las filas de la página para dibujar una sola gráfica, por lo que se requiere inicialización propia para Ranking.
5. **Tabla y navegación**. Usar `distribution`, `manager-scroll` y `manager-pages`. Mostrar ubicación junto al nombre enlazado de cada plantel. Al activarlo, actualizar el perfil y destacar la fila sin recalcular posiciones. Paginar de 20 en 20, mostrar «Planteles X–Y de Z», «Anterior» y «Siguiente». Ajustar la página solicitada al rango disponible. Al paginar, retirar el foco de plantel si queda fuera de la página. Las gráficas mantienen su universo y orden.
6. **Detalle**. Bajo la tabla, mostrar muestras insuficientes, el desglose de exclusiones y varianzas y las equivalencias. Mantener visible el aviso de resultado preliminar cuando proceda.

### Ficha de cálculo e incidencias

Junto al resumen de filtros, un botón abre un diálogo modal con el periodo y alcance activos. Permitir cerrar con Escape y botón, devolver el foco y mantener la página actual. Disponer dos grupos de indicadores adaptables a móvil. Las siguientes cifras son ejemplos de presentación y nunca constantes del sistema.

| Indicador | Cálculo | Ejemplo |
| --- | --- | ---: |
| Documentos seleccionados | Alumnos válidos más exclusiones únicas dentro del alcance | 6751 |
| Alumnos válidos | Tamaño de P | 5577 |
| Escuelas con al menos cinco alumnos | Tamaño de S tras unificar planteles | 156 |
| Media global | Media individual de P | 8.38 |
| Hombres | Media de los hombres de P | 8.20 |
| Mujeres | Media de las mujeres de P | 8.54 |
| Diferencia | Media de mujeres menos media de hombres antes del redondeo | 0.34 |

Recalcular con cada cambio de periodo, carrera o equivalencias. Mostrar «Sin dato» en medias ausentes y en la diferencia si falta algún grupo. La selección de plantel y ambas paginaciones conservan el universo estadístico.

### Paginación de equivalencias

Usar `paginaEquivalencias` independiente de `pagina`. El servidor ordena por escuela y ubicación, limita el índice al rango válido y entrega a Razor hasta diez variantes, incluidas las opciones de aprobación. El cálculo y el total de pendientes utilizan la población completa. Mostrar intervalo, total y navegación Anterior/Siguiente. Mantener filtros, perfil y página de posiciones, abrir el panel al navegar y volver a la misma página tras confirmar. Al cambiar periodo o carrera, reiniciar ambas páginas.

Reutilizar el comportamiento de carga de [manager.js](../wwwroot/js/manager.js) para filtros y navegación. Activar los esqueletos de las tarjetas durante la espera real, marcar `aria-busy`, anunciar «Cargando ranking» mediante `role="status"` y limpiar la carga en `pageshow`. Conservar tipografía, espaciado, realce al pasar el puntero, foco visible, temas y movimiento reducido de Manager. En móvil, apilar los paneles y limitar el desplazamiento horizontal a cada región. Ante fallo de Atlas, devolver HTTP 503 con el panel de alerta y «Reintentar» dirigido a `rankin`.

### Contenido y alcance de los resultados

**Tabla principal.** Incluir solo escuelas con nⱼ ≥ 10. Columnas en orden de lectura — escuela, alumnos, promedio bruto, promedio ajustado, intervalo del 95 %, posición bruta, posición ajustada y cambio de posición. Calcular ambas posiciones en el mismo conjunto elegible, de mayor a menor según la media respectiva. Propuesta para empates exactos — compartir posición y saltar los puestos ocupados (1, 1, 3). Ordenar visualmente por ajustado descendente y después por nombre canónico e identificador estable.

**Cambio = posición bruta − posición ajustada.** Pasar del puesto 8 al 3 se presenta como «↑ 5, sube cinco lugares». Un cambio negativo indica descenso y cero indica «Sin cambio». Mantener las posiciones globales al paginar.

**Muestra insuficiente.** Listar aparte los planteles con 1 a 9 alumnos admitidos, con nombre, n y bruto, sin posiciones ni cambio. Si ninguno alcanza 10, indicarlo y mantener esta sección y el embudo. Si P está vacío, mostrar «Sin promedios válidos para este corte».

| Gráfica | Población y lectura |
| --- | --- |
| 1. Mejores promedios ajustados | Barras horizontales para las primeras 15 filas elegibles o todas si hay menos. Mayor arriba. Eje horizontal en puntos. Trazar los dos extremos del intervalo con marcas visibles y ampliar el eje si es necesario. Resolver el corte de 15 con el orden de la tabla. |
| 2. Bruto frente a ajustado | Dispersión de todos los elegibles con X = gⱼ, Y = Aⱼ, misma escala y diagonal de igualdad. La distancia vertical indica cambio de promedio. Diferenciar subida, bajada y empate de posición mediante símbolos y texto según el cambio calculado en la tabla. |
| 3. Embudo de tamaño y promedio | Dispersión con X = nⱼ e Y = gⱼ para **todos** los planteles con nⱼ ≥ 1. Marcar la media global y el umbral de 10. Distinguir las muestras insuficientes. Permitir observar la dispersión de escuelas pequeñas sin imponer una forma a los datos. |

Usar tarjetas SAMMVS, Chart.js local y estados de carga accesibles durante la espera real. Ofrecer los valores de cada punto por teclado y en tabla, incluidos escuela y n. Conservar legibilidad a 360 px y en escritorio, en ambos temas. Si Atlas falla o falta configuración, mostrar «No se pudo consultar MongoDB Atlas», retirar los resultados anteriores y ofrecer reintento. Distinguir este fallo de una consulta válida sin alumnos.

## Ejemplo resuelto con datos sintéticos

Cada fila representa diez matrículas distintas. En total hay veinte.

| Plantel | 5 hombres | 5 mujeres | Bruto | Residuo medio |
| --- | ---: | ---: | ---: | ---: |
| Norte | 9 cada uno | 10 cada una | 9.50 | +1 |
| Sur | 7 cada uno | 8 cada una | 7.50 | −1 |

μ = 8.50, μ de hombres = 8 y μ de mujeres = 9. Los veinte residuos suman cero. σ² = 20/19. La varianza muestral de +1 y −1 es 2. Por tanto, τ² = 2 − (20/19) × 0.1 = 36/19. Ambos factores valen 18/19 y el margen es 1.96 × 6/19 ≈ 0.618947.

| Escuela | Alumnos | Bruto | Ajustado | Intervalo | Pos. bruta | Pos. ajustada | Cambio |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: |
| Norte | 10 | 9.50 | 9.45 | [8.83, 10.07] | 1 | 1 | 0 |
| Sur | 10 | 7.50 | 7.55 | [6.93, 8.17] | 2 | 2 | 0 |

## Criterios de aceptación

| ID | Prueba y resultado esperado |
| --- | --- |
| CA-03-01 | Integración MongoDB. Con dos periodos, programas autorizados y ajenos, comprobar catálogo, aislamiento y recálculo. Un duplicado en otra carrera ajena no altera los resultados. Comprobar exclusión de referencias inválidas y rechazo de nombres ausentes o parecidos. |
| CA-03-02 | Unitarias e integración. Conservar 0.01 y 10. Excluir 0, −1, 10.01, nulos y textos mal formados. Unificar Hombre/HOMBRE y Mujer/MUJER. Nueve admitidos y un «Otro» dejan n = 9. Probar matrícula repetida entre carreras, cero o dos antecedentes y especialidad inexistente. Cada documento excluido cuenta una vez. |
| CA-03-03 | Integración. Combinar las variantes de CETIS y separar CBTIS y homónimos de otro municipio. Dos variantes dudosas de 6 y 4 alumnos permanecen separadas hasta confirmar la unión. Después forman un elegible de 10 y se recalculan S, parámetros y posiciones. |
| CA-03-04 | Unitarias. Reproducir el ejemplo anterior con tolerancia absoluta de 10⁻⁹ en valores sin redondear y coincidencia exacta en presentación. La suma de residuos por sexo es cero dentro de la tolerancia. |
| CA-03-05 | Unitarias. Con tamaños 1, 4, 5, 9 y 10, todos aportan a P, solo 5, 9 y 10 a S y únicamente 10 al ranking. Un alumno con 10 aparece en el embudo y en muestras insuficientes. |
| CA-03-06 | Unitarias. Verificar P vacío, un solo plantel en S, τ² negativa y notas idénticas. Aplicar las convenciones documentadas sin divisiones inválidas ni posiciones inventadas. |
| CA-03-07 | Unitarias. Con brutos A > B > C y ajustados B = C > A, mostrar B y C en primer lugar, A en tercero y cambios +1, +2 y −2 respectivamente. Dos valores distintos que se muestran iguales conservan su orden real. |
| CA-03-08 | Navegador. Con 16 elegibles y 3 insuficientes, comprobar 15 barras con intervalos, 16 puntos comparativos y 19 puntos en el embudo. Con dos elegibles mostrar dos barras. Verificar concordancia con las tablas al paginar. |
| CA-03-09 | MVC y accesibilidad. Comprobar que buscar un plantel conserva su posición. Probar espera, vacío, caída de Atlas sin sustitución de fuente y reintento, revisión de equivalencias, teclado, ambos temas y tamaños móvil y escritorio. Ninguna corrección deja visible el resultado anterior como vigente. |
| CA-03-10 | Seguridad y origen. Ejecutar el recorrido usando exclusivamente Atlas. Verificar que los filtros y valores corresponden a sus colecciones y que las consultas no escriben. Probar autorización y antifalsificación en la revisión, aislamiento entre sesiones y ausencia de credenciales, matrículas o documentos individuales en respuestas y registros. Solo la aprobación autorizada puede persistir equivalencias en Atlas. |
| CA-03-11 | MVC. Desde Manager, activar «Ver ranking» sin JavaScript con un periodo y una carrera individual. Verificar la ruta, la acción GET `rankin`, la vista `rankin.cshtml`, el mismo layout y los filtros. Probar el acceso directo sin periodo y el retorno con «Volver a Bachilleratos». |
| CA-03-12 | Navegador. Entre Manager y Ranking conservar el conjunto de cuatro carreras o la carrera individual. Verificar la correspondencia de plantel y el rechazo de programas ajenos. |
| CA-03-13 | E2E. Con 21 elegibles, comprobar 20 filas y luego una, puesto global 21 y las mismas tres gráficas. Seleccionar el plantel desde la tabla, verificar las seis tarjetas y cambiar de carrera. Comparar con Manager el orden de los bloques, carga, foco, temas y adaptación a 360 px y escritorio. Verificar HTTP 503, reintento y restauración al volver atrás. |
| CA-03-14 | MVC. Con 22 variantes, recibir 10, 10 y 2 filas, sin opciones adicionales en el formulario. Verificar límites, filtros y página independiente del ranking. |
| CA-03-15 | Navegador. Abrir el modal, verificar siete cifras, cambiar de carrera y comprobar el recálculo. Probar cierre por teclado, retorno del foco, móvil y ausencia de un sexo. |

## Diseño y tareas de CU-03

Seguir la [arquitectura](architecture.md) del monolito modular. Implementar en Infrastructure una consulta específica de ranking con MongoDB.Driver siguiendo el patrón de [ConsultaBachilleratosAtlas](../../Panorama.Infrastructure/Bachilleratos/ConsultaBachilleratosAtlas.cs). Los agregados actuales de Manager no conservan las notas por sexo y admiten cero. Proyectar solo los campos necesarios y agrupar en Atlas por variante y sexo con conteo, suma y suma de cuadrados de las notas válidas. Domain puede obtener la suma de cuadrados de residuos de cada sexo como Σx² − (Σx)²/n y sumar los resultados antes de dividir por el total de alumnos menos uno. Application coordina la consulta y la revisión. MVC entrega a Razor un único resultado agregado para tablas y gráficas. Rechazar revisiones obsoletas y hacer idempotente la confirmación.

| Tarea | Responsable técnico | Depende de | Pruebas previstas |
| --- | --- | --- | --- |
| T-03-01 Consultar Atlas, resolver filtros y depurar relaciones | Infrastructure y Domain | Contrato de colecciones | CA-03-01, CA-03-02 |
| T-03-02 Resolver equivalencias y versionar la revisión | Infrastructure, Application y MVC | T-03-01 | CA-03-03, CA-03-10 |
| T-03-03 Calcular parámetros, intervalos y posiciones | Domain | T-03-01 y T-03-02 | CA-03-04 a CA-03-07 |
| T-03-04 Integrar el enlace en Manager, la acción rankin y la vista rankin.cshtml con el informe accesible | MVC | T-03-03 | CA-03-08, CA-03-09, CA-03-11 a CA-03-15 |
| T-03-05 Verificar el recorrido y conciliar el corte | QA y Dirección académica | T-03-04 | CA-03-01 a CA-03-15 |

## Operación y verificación

- La consulta utiliza la misma conexión y base que Manager. Requiere lectura sobre las cuatro colecciones de origen y `equivalencias_ranking`. Revisar en Atlas los índices de `alumnos.periodoEscolar` y `datos_bachillerato.alumnoId` antes de evaluar tiempos del corte completo.
- Para habilitar las aprobaciones, configurar `Ranking__ClaveRevision` mediante el almacén de secretos del despliegue con un valor aleatorio de al menos 24 caracteres. Distribuirlo solo a revisores autorizados y servir la aplicación por HTTPS. En ausencia de clave, la tabla es de solo lectura. La clave compartida no identifica al revisor individual.
- El POST valida el token antifalsificación, la clave, el origen y la versión. Solo necesita permisos de inserción y actualización en `equivalencias_ranking`. El documento por periodo usa `_id` igual al periodo, `decisiones` por identificador de variante, `version` incremental y `actualizada` en hora del servidor. Al confirmar un nombre, la decisión se aplica a todas las carreras del periodo. Repetir el mismo nombre confirmado es idempotente. Una decisión obsoleta distinta devuelve 409. Se conserva el estado vigente.
- [Pruebas de CU-03](../../Panorama.Tests/RankingTests.cs). Ejecutar `dotnet test Analisis.Academico.sln -m:1` con `SAMMVS_TEST_MONGO` apuntando exclusivamente a una réplica aislada de pruebas. Se verificaron fórmulas, filtros, relaciones, incidencias, concurrencia y respuestas MVC.
- Verificación del filtro, CA-03-14 y CA-03-15 en Edge a 1440 y 360 px. Con 450 matrículas sintéticas distribuidas entre las cuatro carreras autorizadas y una ajena, se seleccionaron 365 en conjunto y 95 al elegir Ingeniería. La media global pasó de 8.06 a 8.11. Se comprobaron siete indicadores, cierre con Escape y retorno del foco. Las 24 variantes se repartieron en 10, 10 y 4 filas y el selector de revisión mostró las mismas cantidades. La suite completa pasó con 22 pruebas y ninguna omisión.
- Pendiente de validación institucional en Atlas con Dirección académica. Conciliar el corte, confirmar el tratamiento de duplicados, las convenciones estadísticas, el acceso a agregados de un solo alumno y la asignación de revisores.

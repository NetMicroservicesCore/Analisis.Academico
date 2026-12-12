# CU-05 · analitica

**Bachilleratos de procedencia de las cuatro carreras — cuántos alumnos aportan y con qué promedio llegan**

**Estado** — Implementado, con equivalencias pendientes de validación institucional. **Actor** — Dirección académica. **Módulo** — Bachilleratos. **Corte de referencia** — septiembre a diciembre de 2026 (`2026-3`).

## Resultado esperado

En una sola pantalla, identificar qué planteles aportan más estudiantes, cuáles presentan los promedios de ingreso más altos y cuáles conviene considerar para nivelación y seguimiento. Mostrar de inmediato si los planteles de mayor volumen se encuentran por debajo del promedio general. El análisis describe a los alumnos de este periodo y no califica la calidad de la enseñanza de cada escuela.

El primer bloque responde a «¿Cuántos llegan?». Los otros dos responden a «¿Con qué promedio llegan?». Un alumno sin nota válida cuenta en la primera pregunta. Solo quienes tienen una nota válida sustentan la segunda.

## Navegación y contrato MVC

1. En [Manager.cshtml](../Views/BahilleratosManager/Manager.cshtml), dentro de `heading-actions`, colocar el enlace visible **analitica** inmediatamente después de **Ver ranking** y antes de **Academico-Familiar**. Usar `asp-controller="BahilleratosManager"` y `asp-action="analitica"`. Conservar los otros enlaces, el acceso por teclado y el funcionamiento sin JavaScript.
2. Reutilizar [BahilleratosManagerController](../Controllers/BahilleratosManagerController.cs), respetando su grafía actual. Acción de consulta `[HttpGet] public async Task<IActionResult> analitica(string? periodo, string? carrera, CancellationToken ct = default)`. Ejemplo de acceso directo `GET /BahilleratosManager/analitica?periodo=2026-3`.
3. Crear `Analisis.Academico/Views/BahilleratosManager/analitica.cshtml` y `AnaliticaViewModel`. Devolver `View("analitica", modelo)`. Conservar `_PanoramaLayout`, título «Analítica de bachilleratos · SAMMVS», Bachilleratos activo y navegación en la misma pestaña.
4. Al entrar, transmitir periodo y carrera individual de Manager. Omitir plantel y página para comparar todos los bachilleratos del alcance. En acceso directo sin periodo, elegir el más reciente disponible como en Manager. Mostrar el periodo efectivo en el encabezado. «Volver a Bachilleratos» conserva periodo y carrera. Atrás restaura la consulta previa.
5. Arriba colocar un único selector **Carrera**, con «Todas» y las opciones autorizadas que existan en Atlas. Usar un formulario GET con periodo preservado y «Aplicar filtros». Al cambiar la selección, actualizar URL, encabezado, advertencias, tres bloques, detalles y descarga juntos. Para cambiar el periodo, regresar a Manager.
6. En la misma franja, colocar **Descargar tabla**. Propuesta de acción auxiliar en el mismo controlador — `GET /BahilleratosManager/DescargarAnalitica?periodo=2026-3`, con el parámetro opcional `carrera`. Aplicar las mismas validaciones y permisos que en pantalla.

## Fuente y población

**MongoDB Atlas es la única fuente operativa.** Reutilizar la configuración institucional de `uttt_mixto_vs`. La hoja «Base de datos» del enunciado identifica la procedencia histórica de las columnas. El usuario consulta los datos ya registrados sin adjuntar un libro. El flujo de lectura es independiente de la importación de [CU-01](CU-01-carga-matricula.md).

| Colección | Campos y relación | Regla |
| --- | --- | --- |
| `programas_educativos` | `_id`, `programaEducativo` | Resolver por igualdad exacta todos los identificadores de los cuatro nombres admitidos. Deduplicar etiquetas del selector. |
| `alumnos` | `periodoEscolar`, `programaEducativoId`, `_id`, `matricula` | Filtrar periodo y programas permitidos antes de unir. Una matrícula por periodo aporta como máximo una observación. |
| `datos_bachillerato` | `alumnos._id → alumnoId`, `promedioGeneral`, `especialidadBachilleratoId` | Conservar al alumno cuando falta la nota. Comprobar cardinalidad antes de expandir los resultados. |
| `especialidades_bachillerato` | `especialidadBachilleratoId → _id`, `escuela`, `municipio`, `estado`, `pais` | Identificar el plantel y distinguir localidades. Varias especialidades pueden corresponder a una escuela. |
| `equivalencias_ranking` | Documento del periodo, versión y decisiones por variante de origen | Reutilizar las equivalencias aprobadas de [CU-03](CU-03-ranking.md). Conservar la misma identidad para todos los filtros. |

### Carreras admitidas

Usar exclusivamente `programas_educativos.programaEducativo`, con comparación binaria exacta. Compartir los nombres definidos en [CarrerasManager.Permitidas](../../Panorama.Application/Bachilleratos/ConsultaBachilleratos.cs).

1. INGENIERÍA EN TECNOLOGÍAS DE LA INFORMACIÓN E INNOVACIÓN DIGITAL
2. LICENCIATURA EN ADMINISTRACIÓN
3. LICENCIATURA EN CONTADURÍA
4. LICENCIATURA EN NEGOCIOS Y MERCADOTECNIA

Excluir referencias ausentes, programas ajenos y nombres parecidos. No filtrar por descripción, nombre largo, sexo, edad, estatus o cuatrimestre. «Todas» abarca las cuatro carreras del periodo. Si falta alguna en el catálogo, señalar la cobertura incompleta y evitar presentar una referencia parcial como general de las cuatro. Distinguir una carrera existente sin matrícula. Rechazar filtros desconocidos con HTTP 400 sin ampliar el alcance.

### Identidad y faltantes

- Propuesta de conciliación — detectar matrículas vacías o duplicadas dentro del periodo y las cuatro carreras, antes del filtro individual. Preservar ceros iniciales. Contar una vez los duplicados idénticos. Apartar los conflictos de identidad o de carrera y mostrar el motivo, sin seleccionar arbitrariamente una fila.
- Con identidad válida y sin antecedente, enlace roto, escuela vacía o plantel ambiguo, contar al alumno en «Procedencia sin identificar». Si varias referencias válidas convergen al mismo plantel, contar al alumno una vez. Cuando las notas sean contradictorias, conservar el volumen y registrar una nota sin validar.
- Convertir `promedioGeneral` numérico o texto decimal simple con punto o coma. Aceptar únicamente valores finitos en `(0, 10]`. Vacíos, nulos, errores, cero, valores fuera de escala y textos mal formados cuentan como «Sin promedio válido». Nunca imputar cero ni redondear antes de validar.
- Procesar las cuatro carreras en una misma consulta lógica del periodo. Conservar recuentos y sumas por variante y carrera, de modo que el filtro individual no altere la referencia común. No enviar al navegador matrículas, expedientes, nombres de alumnos ni notas individuales identificadas.

## Normalización y revisión de planteles

1. Conservar la denominación original. Para comparar, convertir a mayúsculas, eliminar acentos, reemplazar signos por espacios, compactar separadores y recortar extremos. Aplicar el mismo criterio a la ubicación.
2. Identificar primero **Otras modalidades** por denominación completa normalizada. Incluir «PREPARATORIA ABIERTA» y «ACUERDO NÚMERO 286» y sus equivalencias confirmadas. No excluir por coincidencia parcial. Presentarlas separadas por modalidad, sin posición.
3. Unificar CETIS, CBTIS y CONALEP por familia y número inequívoco, aceptando siglas separadas, prefijos de número y ceros iniciales. «C.E.T.I.S. Núm. 091» y «CETIS 91» de la misma localidad forman un plantel. Conservar separados CBTIS 91 y planteles homónimos en localidades diferentes. Enviar casos ambiguos a revisión.
4. Aplicar las equivalencias manuales por identificador de origen y ubicación antes de sumar. Para el caso conocido, proponer la unión de «Prep. Federal por Cooperación Profa. Sara Robert» y «Profr. Sara Robert» en un único plantel, confirmando la localidad. Tras aprobación, ambas variantes deben sumar en una sola fila. No generalizar esa coincidencia a otros nombres por semejanza textual.
5. Incorporar la columna **Nombre corto** como atributo de presentación de la identidad canónica. Ejemplos — «CBTIS 200, Tepeji» y «CBT Apaxco». Priorizar el alias aprobado. En su ausencia usar familia y número con localidad, o nombre legible del catálogo. Si dos etiquetas colisionan, añadir ubicación suficiente. Mantener el nombre completo disponible. Un cambio de alias no fusiona escuelas ni modifica cantidades.

### Tabla de equivalencias

En el detalle desplegable «Revisar equivalencias», generar una fila por variante y ubicación del filtro, incluidas aquellas sin notas válidas. Columnas — nombre original, localidad, alumnos, nombre normalizado, regla, tipo de procedencia, plantel propuesto, plantel definitivo, nombre corto y estado. Paginar en servidor de diez en diez, manteniendo los tres bloques globales. Mostrar el total de variantes, pendientes y versión. Marcar el resultado como preliminar mientras existan correspondencias dudosas.

Reutilizar el mecanismo de aprobación de CU-03, ampliando su cobertura a variantes sin promedio. Permitir confirmar, corregir o mantener separadas las variantes y editar el nombre corto sin sobrescribir la denominación original. Propuesta de persistencia — ampliar el documento de equivalencias del periodo con alias por plantel y clasificaciones por variante, compatibles con las decisiones actuales. La lectura no escribe. Exigir revisión autorizada y antifalsificación para cambios, comprobar procedencia y versión en servidor, hacer idempotente la repetición y devolver 409 si otra revisión ya cambió esa versión. Una aprobación aplica al periodo completo e invalida agregados anteriores. No modificar las colecciones académicas de origen ni las reglas estadísticas de CU-02, CU-03 o CU-04.

## Contrato de indicadores

Sea **N** el número de alumnos únicos del periodo y filtro después de resolver la identidad. Para cada plantel j, **Tⱼ** es el total de alumnos, **Vⱼ** el número con promedio válido y **Sⱼ** la suma de notas válidas.

| Indicador | Cálculo y presentación |
| --- | --- |
| Alumnos aportados | Tⱼ incluye a quienes carecen de promedio válido. Ordenar por Tⱼ descendente. Empatar por nombre canónico, ubicación e identificador estable. |
| Sin promedio válido | Tⱼ − Vⱼ. Conciliar el total de notas ausentes con todos los tipos de procedencia. |
| Promedio del plantel | Sⱼ / Vⱼ si Vⱼ > 0. Con Vⱼ = 0 mostrar «Sin promedio». Usar media aritmética individual sin ajustes por sexo o tamaño. |
| Muestra suficiente | «Todas» requiere Vⱼ ≥ 10. Una sola carrera requiere Vⱼ ≥ 5 y presenta «Referencial · mínimo 5 alumnos con promedio válido». Aplicar después de unificar nombres y filtrar. |
| Pocos alumnos | Para 10 ≤ Vⱼ ≤ 14 mostrar «Pocos alumnos». Propuesta para una sola carrera — ampliar el aviso a 5–9 además de 10–14. Con Vⱼ ≥ 15 omitirlo. |
| Muestra insuficiente | Planteles con Vⱼ inferior al mínimo activo, incluido cero. Participan en el conteo de aportación, el detalle y la descarga. Quedan sin posición de promedio. |
| Referencia general G | Suma de notas válidas de las cuatro carreras del periodo dividida entre el número de alumnos con nota válida de las cuatro. Cada alumno pesa una vez. Mantener G al elegir una carrera. Nunca promediar medias de escuelas ni fijar 8.4 en código. |
| Concentración | Para K = mínimo entre 10 y el número de planteles con alumnos, sumar Tⱼ de los primeros K. Calcular 100 × suma / N y redondear al entero más cercano para la frase destacada. Si N = 0 no calcular. |

**Decisión propuesta sobre denominadores.** Las modalidades y procedencias sin identificar forman parte del total N y de G cuando hay una nota válida inequívoca. Se excluyen de las posiciones, del top 10, de «Otros bachilleratos», del mínimo por escuela y de los cuadrantes. De este modo, «de los alumnos» se refiere a toda la matrícula seleccionada. Mostrar el alcance en la ficha de cálculo.

**Conciliación obligatoria**

- N = alumnos del top 10 + alumnos de Otros bachilleratos + alumnos de Otras modalidades + alumnos de Procedencia sin identificar.
- Para cada grupo, total = con promedio válido + sin promedio válido.
- Planteles identificados = elegibles + planteles con muestra insuficiente. El número de variantes de nombre puede ser mayor que el de planteles finales.

**Orden y precisión.** Comparar las medias completas, sin redondeos intermedios. Para mejores promedios ordenar de mayor a menor y para los más bajos de menor a mayor. En ambos sentidos, ante igualdad exacta, va primero el plantel con mayor Tⱼ. Si persiste, ordenar por nombre canónico, ubicación e identificador. Asignar números consecutivos de 1 a 5 dentro de cada lista. Mostrar promedios y G con un decimal y mitades alejándose de cero. Para el color y la línea visual, usar los valores mostrados, de forma que dos cifras iguales en pantalla tengan tratamiento neutro. No describir una diferencia invisible al lector.

Si los diez puestos de ambas listas no se pueden cubrir con planteles distintos, mostrar hasta cinco por lista e indicar que hay coincidencias por tamaño del conjunto. Si todos los elegibles comparten media, presentar una lista neutral de empates y explicar la igualdad, sin atribuirles extremos artificiales. Si G no está disponible, omitir línea, color comparativo y conclusión asociada.

## Pantalla y lectura inmediata

Aplicar [diseño SAMMVS](ui-design.md) y [frontend](frontend.md) de [Manager](CU-02-manager-bachilleratos.md) y [Ranking](CU-03-ranking.md). Encabezado compacto con periodo, selector y descarga. Sin fila adicional de indicadores. Bloque 1 a todo el ancho y bloques 2 y 3 en dos columnas equivalentes en escritorio. En móvil apilar 1, 2 y 3. Reservar detalles metodológicos para el botón «Ficha de cálculo» y paneles desplegables inferiores.

### 1. ¿De dónde vienen nuestros alumnos?

- Frase dinámica destacada **«10 bachilleratos aportan el 39% de los alumnos»**. Sustituir cantidad y porcentaje con el cálculo actual, con concordancia singular o plural. Es la única excepción propuesta a la regla de evitar porcentajes en la vista principal. No añadir porcentajes por barra ni desviaciones.
- Barras horizontales sin apilar, en un único color de la paleta SAMMVS. Nombre corto a la izquierda y número entero al final de cada barra. Los primeros diez en orden descendente, incluso si alguno tiene muestra insuficiente para promedio.
- Agregar al final una barra gris «Otros bachilleratos (R)» con R igual al número de planteles restantes y valor igual a la suma de sus alumnos. Mantenerla al final aunque supere al líder. Usar la misma escala de conteos desde cero, con espacio para etiquetas. Si R = 0 omitir la barra.
- Debajo de la frase, mostrar una sola observación basada en los tres primeros. Ejemplo condicionado a los datos — «CBTIS 200, CETIS 91 y CETIS 26 aportan más alumnos y sus promedios están por debajo del general de 8.4. Conviene revisar con ellos las acciones de nivelación». Emitirla solo si esos planteles ocupan esos lugares, alcanzan la muestra y sus medias visibles son inferiores a G. Cuando solo algunos cumplan, nombrar únicamente a esos planteles entre los principales. Si ninguno cumple, omitir la conclusión. Evitar atribuir causas o fijar nombres y cifras en código.

### 2. Bachilleratos con mejores promedios

Lista de los cinco promedios más altos elegibles. Cada fila contiene medalla numerada de 1 a 5, nombre corto, barra horizontal, promedio con un decimal, texto secundario gris «24 alumnos» y aviso de muestra cuando corresponda. En estas listas, «24 alumnos» indica Vⱼ, quienes sustentan el promedio. Aclararlo en el encabezado. Al consultar el detalle se muestran también Tⱼ y las notas faltantes.

### 3. Bachilleratos con promedios más bajos

Misma composición, dimensiones y escala que el bloque 2. El primer lugar corresponde a la menor media elegible con el mismo criterio de desempate. Usar el texto de apoyo «Estos resultados ayudan a orientar la nivelación y el seguimiento». Evitar expresiones que estigmaticen a planteles o alumnos.

### Convenciones visuales compartidas

- Para las dos listas de promedios, barras en la misma escala de 0 a 10 y una línea vertical punteada con etiqueta «General · 8.4» calculada para el periodo. Verde por encima de G, rojo suave por debajo y tono neutro al coincidir. El criterio de comparación prevalece si los cinco mejores quedan por debajo o los cinco inferiores por encima. Incluir indicación textual accesible de la relación.
- Al pasar el cursor, enfocar con teclado o tocar una barra, abrir una ficha compacta con nombre completo, ubicación, total de alumnos, promedio, notas válidas y alumnos sin promedio válido. Mostrar «Sin promedio» o «Muestra insuficiente» cuando proceda. Para la barra gris mostrar los agregados del resto, con media ponderada por notas válidas. Cerrar con Escape o al abandonar el elemento, sin cubrir información esencial.
- Usar `surface panel manager-card`, tipografía Roboto local, radios, bordes, sombras, realce al pasar el puntero y temas claro y oscuro. Mantener contraste, foco visible y valores disponibles en HTML aun sin JavaScript. Reutilizar Chart.js local cuando corresponda.
- **Skeleton cards obligatorias.** Al pulsar «analitica» en Manager, reservar los espacios de los tres bloques aunque Manager esté vacío. Aplicar también en la carga inicial y al filtrar. Anunciar «Cargando analítica de bachilleratos» mediante `role="status"`, marcar `aria-busy` y respetar movimiento reducido. Restaurar al finalizar, fallar o volver mediante `pageshow`. Evitar demoras artificiales, cifras simuladas y parpadeo de resultados anteriores.
- En móvil a 360 px, conservar los números al final de las barras y permitir nombres en dos líneas. Contener el desplazamiento horizontal dentro de tablas extensas. El enlace de descarga no debe dejar la vista en estado de espera.

### Información complementaria

- **Otras modalidades.** Apartado independiente con las dos modalidades y sus totales, válidos, faltantes y media cuando exista. No mezclarlas con la barra gris.
- **Muestra insuficiente.** Panel desplegable con nombre, total, válidos y mínimo exigido. Dejar claro que una escuela puede aparecer entre las más numerosas sin alcanzar el mínimo de promedios.
- **Ficha de cálculo.** Diálogo accesible con periodo, carrera, total, referencia de cuatro carreras, umbral, incidencias, procedencias sin identificar, conciliación y versión de equivalencias. Cerrar con botón o Escape y devolver el foco al activador.
- **Revisar equivalencias.** Detalle secundario bajo los tres bloques, con revisión y paginación según el contrato anterior. Mantener la lectura inicial libre de tablas extensas.

### Opcional · Cantidad contra calidad

Panel plegado inicialmente al pie de la misma vista. Su incorporación no condiciona la entrega de los tres bloques obligatorios. Incluir solo planteles con muestra suficiente. Eje X = total Tⱼ, eje Y = promedio del plantel. Línea horizontal en G y vertical en la mediana de Tⱼ de los elegibles del filtro. Si el número de planteles es par, promediar los dos valores centrales.

Cuadrantes — «Mucho volumen, buen promedio», «Mucho volumen, promedio bajo», «Poco volumen, buen promedio» y «Poco volumen, promedio bajo». Usar Tⱼ ≥ mediana para el lado de mayor volumen y media ≥ G para el lado superior. Al coincidir exactamente con una línea, indicar «En la referencia» en la ficha.

Etiquetar como máximo ocho puntos distintos. Propuesta — los cuatro de mayor volumen y después los cuatro restantes con mayor distancia absoluta a G. Desempatar por volumen y nombre. Permitir consultar el resto por foco y puntero. CBTIS 200 se destaca solo si satisface las reglas del periodo. Sin referencia o sin elegibles, mostrar el motivo de indisponibilidad.

## Descarga y estados

Propuesta de formato — libro XLSX de salida `Analitica-bachilleratos-{periodo}-{alcance}.xlsx`. Generarlo en servidor con el mismo corte, selección y versión de equivalencias del informe. Si cambió la versión, solicitar actualizar la pantalla antes de descargar. No introducir un segundo origen de datos.

| Hoja | Contenido |
| --- | --- |
| Bachilleratos | Una fila por plantel canónico del filtro, incluidos los de muestra insuficiente o sin promedio. Nombre corto y completo, ubicación, total, válidos, sin promedio válido, media, estado de muestra, aviso, posición por volumen y posiciones de promedio cuando correspondan. |
| Otras modalidades | Totales separados por modalidad y procedencias sin identificar, sin posiciones. |
| Ficha de cálculo | Periodo, carrera, carácter referencial, cobertura, referencia general, umbral, versión, fecha de generación, exclusiones y conciliación. |

No limitar la exportación al top 10, a los cinco extremos o a una página. Los 319 planteles son una referencia preliminar. Escribir textos como celdas literales, sin activar fórmulas o vínculos, y conservar tipos numéricos. No exportar información individual, identificadores de alumno ni credenciales.

Estados mínimos — sin alumnos, sin planteles identificados, sin promedios válidos, sin planteles con muestra suficiente, datos preliminares, catálogo incompleto y fallo de Atlas. Si hay volumen pero no hay medias elegibles, conservar el bloque 1 y explicar los mínimos en los otros dos. En fallo de consulta responder HTTP 503 y permitir «Reintentar» con filtros intactos. No ofrecer resultados de un periodo anterior.

## Ejemplo resuelto con datos sintéticos

En «Todas», 100 alumnos únicos. Once planteles identificados aportan 93 alumnos. Cinco corresponden a Preparatoria Abierta y dos tienen procedencia sin identificar. Para ilustrar la referencia general, estos siete tienen nota válida inequívoca.

| Procedencia | Total | Válidos | Sin promedio válido | Suma de notas | Media visible |
| --- | ---: | ---: | ---: | ---: | ---: |
| A | 24 | 20 | 4 | 160 | 8.0 |
| B | 16 | 12 | 4 | 108 | 9.0 |
| C | 15 | 10 | 5 | 78 | 7.8 |
| D | 9 | 9 | 0 | 90 | 10.0 |
| E | 8 | 0 | 8 | 0 | Sin promedio |
| F a K, con 6, 5, 4, 3, 2 y 1 alumnos | 21 | 0 | 21 | 0 | Sin promedio |
| Preparatoria Abierta | 5 | 5 | 0 | 35 | 7.0 |
| Procedencia sin identificar | 2 | 2 | 0 | 16 | 8.0 |
| **Total** | **100** | **58** | **42** | **487** | **8.4** |

- G = 487 / 58 = 8.39655… → 8.4. La referencia no depende de cuántos planteles alcanzan el mínimo.
- Los diez primeros suman 92 alumnos. La frase indica «10 bachilleratos aportan el 92% de los alumnos». «Otros bachilleratos (1)» suma uno. Conciliación — 92 + 1 + 5 + 2 = 100.
- Mejores en orden B, A, C. Más bajos en orden C, A, B. Solo hay tres elegibles, por lo que se avisa del solapamiento. B y C muestran «Pocos alumnos». D tiene 10.0 pero nueve notas válidas y queda como muestra insuficiente. E aporta ocho estudiantes al volumen.
- Si los nueve estudiantes de D pertenecen a la carrera seleccionada, D entra al ranking individual con «Referencial» y «Pocos alumnos». G permanece en 8.4. Si A y C son los únicos de los tres líderes por debajo de la referencia, el mensaje de seguimiento menciona únicamente a A y C.

## Arquitectura y documentación de métodos

Aplicar la [arquitectura modular](architecture.md) en el proceso MVC. Reutilizar contratos y normalización de Bachilleratos donde sean compatibles. Los agregados de Manager admiten cero y los de Ranking exigen sexo válido. Ambos difieren del contrato de CU-05. Construir una consulta propia que conserve alumnos sin nota, sin duplicar conexiones ni exponer expedientes al cliente.

Documentar en XML cada método C# nuevo o modificado, incluidas funciones auxiliares y pruebas. Usar JSDoc para las funciones y eventos JavaScript y comentarios Razor para responsabilidades de presentación. Explicar propósito, entradas, retorno, unidades, nulos, precisión, errores, cancelación y efectos cuando apliquen. Registrar los servicios en `Program.cs` y documentar sus contratos.

| Capa y método previsto | Responsabilidad |
| --- | --- |
| MVC · `analitica`, `DescargarAnalitica` | Validar el alcance, invocar Application y devolver `analitica.cshtml` o el documento según corresponda. |
| MVC · `AnaliticaViewModel.Crear` | Armar selector, estados, tres bloques, fichas y enlaces con un único resultado agregado. |
| Application · `ConsultarAnalitica.EjecutarAsync` | Coordinar lectura del periodo completo, versión, referencia común, filtro, agrupación y conciliaciones. |
| Infrastructure · `ResolverProgramasAsync`, `LeerAportacionesAsync` | Consultar Atlas por identificadores BSON, comprobar cardinalidad, conservar faltantes y proyectar conteos, notas y claves de procedencia. |
| Domain · `ValidarPromedio`, `ClasificarProcedencia`, `ResolverPlantel`, `ObtenerNombreCorto` | Distinguir nota válida, modalidad, origen desconocido, equivalencias y alias de presentación. |
| Domain · `CalcularReferencia`, `AgruparPlanteles`, `OrdenarAportaciones`, `OrdenarPromedios` | Calcular medias ponderadas por alumno, mínimos, empates y posiciones globales. |
| Domain · `ResumirConcentracion`, `DeterminarSeguimiento`, `CalcularCuadrantes` | Emitir datos verificables de los líderes, agrupado gris, coincidencias bajo G y gráfico opcional. |
| Application · `ConsultarEquivalenciasAsync`, `ConfirmarEquivalenciaAsync` | Paginar variantes, validar autorización y asegurar consistencia de revisiones junto con CU-03. |
| Infrastructure · `GenerarTablaAsync` | Construir el XLSX completo desde agregados verificados, sin ejecutar contenido externo. |
| JS · `inicializarAnalitica`, `actualizarCarga`, `abrirFicha`, `cerrarFicha`, `actualizarTema` | Gestionar navegación, espera, foco, interacción equivalente en tacto y teclado, temas y restauración. |

## Criterios de aceptación

| ID | Evidencia esperada |
| --- | --- |
| CA-05-01 | MVC. Desde Manager verificar el texto exacto «analitica» inmediatamente después de «Ver ranking», ruta, acción, vista, retorno y preservación de periodo y carrera sin limitar por plantel. |
| CA-05-02 | Integración. En una réplica aislada, introducir un quinto programa con descripción coincidente y otro periodo. No afectan N, G ni filtros. Rechazar carrera ajena y señalar cobertura incompleta. |
| CA-05-03 | Unitarias. Resolver variantes con signos, acentos y ceros iniciales. Separar familias y localidades. La unión aprobada de Sara Robert conserva la suma de alumnos. Un alias modificado conserva posiciones. |
| CA-05-04 | Integración. Preparatoria Abierta y Acuerdo Número 286 figuran aparte. Un alumno sin escuela aparece en procedencia sin identificar. Conciliar sin doble conteo incluso con antecedentes múltiples. |
| CA-05-05 | Unitarias. Para notas 0, vacía, «7..2», 8, 10 y 11 en un plantel, obtener seis alumnos, dos válidos, cuatro faltantes y media 9.0. Mantener el plantel en el volumen. |
| CA-05-06 | Unitarias. Verificar mínimos con 4, 5, 9, 10, 14 y 15 válidos y el estado referencial. Al filtrar por carrera, G permanece constante. Promedios idénticos favorecen mayor Tⱼ en ambas listas. |
| CA-05-07 | Unitarias. Reproducir el ejemplo resuelto, incluidos 92 %, G = 8.4, tres elegibles, ocho insuficientes y un plantel en la barra gris. Con diez o menos escuelas, omitir la barra gris. |
| CA-05-08 | E2E. Validar máximo de diez barras individuales, dos listas de hasta cinco, medallas, etiquetas enteras, referencia punteada, colores relativos, empates y casos de listas solapadas. |
| CA-05-09 | E2E. Con tres líderes bajo G, mostrar sus nombres. Al superar uno de ellos la referencia o perder la muestra, retirarlo del mensaje. No insertar nombres o porcentajes históricos en los resultados. |
| CA-05-10 | E2E. Consultar fichas con puntero, tacto y teclado. Comprobar esqueletos durante espera real, navegación atrás, foco, Escape, modo claro y oscuro, movimiento reducido y anchos de 360 px y escritorio. |
| CA-05-11 | Integración. Con más de 20 variantes verificar páginas de diez, aprobación autorizada, rechazo de cambios obsoletos y actualización de grupos sin alterar resultados por paginación. |
| CA-05-12 | Exportación. Comparar la descarga completa con el alcance visible, incluidos faltantes y muestras insuficientes. Separar modalidades y verificar que no haya datos personales, fórmulas inyectadas ni truncamiento a 319. |
| CA-05-13 | MVC y seguridad. Probar estados vacíos, cero elegibles, fuente desconectada con HTTP 503, reintento, lectura sin escrituras y rechazo de revisiones sin autorización o sin token. |
| CA-05-14 | Opcional. Validar mediana par e impar, ejes, cuatro cuadrantes, límite de ocho etiquetas y accesibilidad de los puntos restantes. |
| CA-05-15 | Revisión técnica. Verificar documentación de métodos, comentarios de contratos y trazabilidad de las pruebas. Confirmar que Manager, Ranking y Academico-Familiar siguen funcionando. |

## Tareas y trazabilidad

| Tarea CU-05 | Responsable | Dependencia | Pruebas previstas |
| --- | --- | --- | --- |
| T-05-01 Confirmar denominadores, alias y casos de revisión | Dirección académica | Catálogo del periodo | CA-05-02 a CA-05-07 |
| T-05-02 Implementar consulta y equivalencias | Infrastructure y Application | T-05-01 | CA-05-02 a CA-05-05, CA-05-11 |
| T-05-03 Calcular aportación, medias y mensajes | Domain y Application | T-05-02 | CA-05-05 a CA-05-09 |
| T-05-04 Integrar enlace, acción, vista y descarga | MVC e Infrastructure | T-05-03 | CA-05-01, CA-05-08 a CA-05-13 |
| T-05-05 Incorporar cuadrantes si se aprueban | MVC y Domain | T-05-03 | CA-05-14 |
| T-05-06 Verificar regresión, privacidad y documentación | QA y Dirección académica | T-05-04 | CA-05-01 a CA-05-13 y CA-05-15. Incluir CA-05-14 si se desarrolla. |

## Verificación de la implementación · 12 de diciembre de 2026

La consulta de solo lectura a Atlas para `2026-3` con las cuatro carreras y equivalencias en versión 0 produjo estos resultados. El tablero vuelve a calcularlos en cada consulta.

| Indicador | Referencia preliminar | Atlas |
| --- | ---: | ---: |
| Alumnos | 1,987 | 1,977 |
| Sin promedio válido | 267 | 272 |
| Variantes | 340 | 341 |
| Planteles | 319 | 318 |
| Planteles con diez o más notas válidas | 40 | 37 |
| Concentración de los diez primeros | 39 % | 39 % |
| Promedio de las cuatro carreras | 8.4 | 8.4 |

Se conciliaron 1,947 alumnos de planteles, 30 de otras modalidades y cero sin procedencia identificada. Hubo 1,705 promedios válidos. Los tres primeros por volumen fueron CBTIS 200 en Tepeji (183 alumnos, 132 notas válidas, 8.0), CETIS 91 en Tula (162, 135, 8.1) y CETIS 26 en Atitalaquia (103, 90, 8.3).

Quedaron 90 variantes para revisión. El conteo puede cambiar al confirmar equivalencias, incluidas las variantes de Sara Robert. La diferencia de diez alumnos respecto al control histórico queda pendiente de conciliación institucional. La aplicación usa los registros de Atlas. Para habilitar la revisión autorizada, configurar el secreto compartido `Ranking__ClaveRevision` de al menos 24 caracteres fuera del repositorio. Sin él, la consulta y la descarga siguen disponibles en modo de lectura.

### Evidencia reproducible

- **CA-05-02 a CA-05-07, CA-05-09 y CA-05-11 a CA-05-14.** Ejecutar `dotnet test Analisis.Academico.sln --no-restore -m:1` con `SAMMVS_TEST_MONGO` apuntando a una réplica aislada. Pasaron 40 pruebas, siete de ellas en [AnaliticaTests](../../Panorama.Tests/AnaliticaTests.cs), sin omisiones. El ejemplo de 100 alumnos reprodujo 92 % y 8.4. Se verificaron las identidades, los mínimos, la mediana, la revisión concurrente, el libro con 321 planteles, los estados vacíos y las respuestas HTTP 400, 409 y 503.
- **CA-05-01, CA-05-08 a CA-05-12 y CA-05-14.** En Edge con datos sintéticos, abrir Manager, seguir «analitica», comprobar diez barras y el resto, diez medallas, fichas, diálogo, cuadrantes, descarga XLSX y segunda página con diez variantes. Filtrar por Administración y verificar el aviso referencial. El recorrido funcionó a 360 y 1440 px.
- **CA-05-15.** Las pruebas de regresión del resto de la solución se ejecutaron junto con las de CU-05. Se integró el gráfico opcional en un panel desplegable. Con un único plantel elegible se presenta una sola ficha sin posiciones comparativas.

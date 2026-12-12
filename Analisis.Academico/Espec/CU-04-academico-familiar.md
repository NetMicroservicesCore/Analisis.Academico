# CU-04 · Academico-Familiar

**Riesgo de promedio bajo de ingreso según estructura familiar e ingreso, ajustado por sexo y carrera**

**Estado** — Implementado y probado. Pendiente de validación institucional de la cohorte y de los criterios de publicación. **Actor** — Dirección académica. **Módulo** — Bachilleratos. **Corte de referencia** — septiembre a diciembre de 2026 (`2026-3`).

## Pregunta y alcance

¿Con qué frecuencia llegan los estudiantes de nuevo ingreso con promedio de bachillerato inferior a 7.5? ¿Cómo cambia esa frecuencia según los progenitores registrados y el ingreso familiar? Comparar los porcentajes observados y estimar las asociaciones ajustadas por sexo y carrera. Examinar también el extremo alto, la interacción y la estabilidad ante otros umbrales.

En el enunciado, las medias de ambos grupos son cercanas (8.399 y 8.390), pero las proporciones bajas son 11.5 % y 17.7 %. La diferencia descriptiva es de 6.2 puntos porcentuales. Estos antecedentes motivan el estudio. La conciliación con Atlas se presenta al final. No inferir convivencia, dependencia económica, fallecimiento o causalidad a partir del registro de nombres. El informe es grupal y no asigna riesgos individuales.

## Navegación y contrato MVC

1. En el encabezado de [Manager](../Views/BahilleratosManager/Manager.cshtml), junto a «Ver ranking», agregar el enlace exacto **Academico-Familiar**. Usar `asp-controller="BahilleratosManager"`, `asp-action="EstudioAcademico"` y el periodo activo. Mantener la navegación en la misma pestaña y el enlace disponible con datos vacíos y sin JavaScript.
2. Reutilizar [BahilleratosManagerController](../Controllers/BahilleratosManagerController.cs), con la grafía existente. Acción de solo lectura `[HttpGet] public async Task<IActionResult> EstudioAcademico(string? periodo, CancellationToken ct = default)`. Ruta de ejemplo `GET /BahilleratosManager/EstudioAcademico?periodo=2026-3`. Devolver `View("estudio", modelo)` explícitamente.
3. Crear `Analisis.Academico/Views/BahilleratosManager/estudio.cshtml`, modelo `EstudioAcademicoViewModel` y título «Academico-Familiar · SAMMVS». Mantener `_PanoramaLayout`, Bachilleratos activo y «Volver a Bachilleratos» con el periodo consultado.
4. Propuesta de alcance — el periodo es el filtro de población. Sin parámetro, seleccionar el último disponible como Manager. Identificar claramente el periodo efectivo. Validar contra Atlas y rechazar periodos desconocidos con HTTP 400. El selector GET «Periodo escolar» y «Aplicar filtros» actualizan conjuntamente URL, tarjetas, tablas y gráficas. No arrastrar filtros de plantel o carrera individual de Manager, pues el modelo necesita contrastar las cuatro carreras. Mostrar esta regla junto al filtro.
5. Mostrar inicialmente «Bajo · < 7.5». Un selector accesible permite examinar «Alto · ≥ 9.0». El cambio actualiza etiquetas, modelo y bosque sin mezclar resultados. Las dos gráficas de barras principales siempre identifican el umbral mostrado. La sensibilidad se consulta en un panel separado.

## Origen y delimitación de la cohorte

Por continuidad con [CU-03](CU-03-ranking.md), **MongoDB Atlas es la única fuente operativa**. La hoja «Base de datos» citada en el enunciado describe la procedencia histórica de los campos. El estudio funciona sin archivos, cargas adicionales ni fuentes de respaldo. Consultar `uttt_mixto_vs` mediante la conexión institucional de Bachilleratos y respetar los tipos BSON de los enlaces.

| Colección | Enlace y proyección mínima |
| --- | --- |
| `programas_educativos` | Leer `_id` y `programaEducativo`. Seleccionar por igualdad exacta con los cuatro nombres autorizados y resolver todos los identificadores correspondientes. |
| `alumnos` | Filtrar por `periodoEscolar` y `programaEducativoId`. Usar `_id` en enlaces, `matricula` solo para unicidad, `sexo` para el ajuste y `grupoId` si la regla institucional de ingreso lo requiere. |
| `grupos` | `alumnos.grupoId → grupos._id`. El campo `cuatrimestre` permite identificar el primero si Dirección aprueba esa aproximación. |
| `datos_bachillerato` | `alumnos._id → alumnoId`. Recuperar únicamente `promedioGeneral`. |
| `padres_familia` | `alumnos._id → alumnoId`. Derivar presencia de `nombrePadre` y `nombreMadre` y clasificar `ingresosFamiliares`. Usar `ingresoMinimo` e `ingresoMaximo` si existen y provienen de equivalencias aprobadas. |

### Carreras obligatorias

Reutilizar los nombres de [CarrerasManager.Permitidas](../../Panorama.Application/Bachilleratos/ConsultaBachilleratos.cs) con coincidencia exacta sobre `programaEducativo` en CU-04. No usar `Descripcion`, `descripcionPrograma`, `NombreLargo`, `nombreLargo`, abreviaturas, coincidencia parcial ni aproximada.

1. INGENIERÍA EN TECNOLOGÍAS DE LA INFORMACIÓN E INNOVACIÓN DIGITAL
2. LICENCIATURA EN ADMINISTRACIÓN
3. LICENCIATURA EN CONTADURÍA
4. LICENCIATURA EN NEGOCIOS Y MERCADOTECNIA

Aplicar la restricción antes de detectar duplicados y consultar detalles. Excluir referencias ajenas o inválidas. Si falta una carrera en catálogo, identificarla y marcar la cobertura incompleta. Distinguir una carrera existente sin alumnos. Mostrar los descriptivos disponibles y advertir si el modelo no cubre las cuatro carreras.

### Qué significa nuevo ingreso

El mapeo actual de [CU-01](CU-01-carga-matricula.md) vincula alumnos con un periodo y grupo. `status` distingue Alta y Baja. Ni Alta ni el periodo demuestran por sí mismos que sea la primera inscripción. Tampoco usar la fecha de ingreso al bachillerato para esa clasificación.

Dirección escolar debe identificar el criterio institucional verificable en Atlas. Si el corte certificado ya es exclusivo de nuevo ingreso, documentar esa certificación. Si se autoriza usar `grupos.cuatrimestre = 1`, rotular «Primer cuatrimestre, aproximación a nuevo ingreso» y contar grupos sin referencia. Mientras no exista regla aprobada, mostrar «Cohorte de nuevo ingreso pendiente de validación» y el diagnóstico del corte sin publicar estimaciones como definitivas. Separar recuentos antes y después de esta condición.

## Preparación y denominadores

Una observación por alumno y periodo. Verificar cardinalidad antes de expandir los enlaces. Propuesta — apartar claves sin matrícula o repetidas dentro del alcance, sin seleccionar la primera por orden. Consolidar especialidades solo si existe una regla aprobada para resolver antecedentes múltiples. En su ausencia, excluir antecedentes ausentes o múltiples de la base de notas.

1. **Promedio.** Convertir de forma segura números BSON o texto decimal simple con punto o coma. Admitir valores finitos en `(0, 10]`. Excluir nulos, vacíos, errores, textos mal formados y valores fuera de rango. Conservar precisión para clasificar.
2. **Sexo.** Recortar espacios y convertir a mayúsculas. Admitir HOMBRE y MUJER. Contar por separado «Otro», vacío y desconocido. Excluirlos del análisis.
3. **Progenitores registrados.** Normalizar cada nombre a mayúsculas sin acentos, sustituir signos por espacios y compactar separadores. Contar solo letras Unicode. Considerar ausente un valor vacío, con menos de seis letras o igual tras normalizar a NO APLICA, NINGUNO, NO TIENE, SIN DATOS, FINADO, NO HAY o SIN PADRE. Comparar el valor entero. Exactamente seis letras son admisibles si el valor no está en la lista.
4. **Estructura.** Dos presentes → «Ambos». Exactamente uno presente → «Un solo progenitor», incluido solo padre. Cero presentes → «Sin progenitores identificables». Si falta el documento familiar o hay varios ambiguos, registrar la incidencia y dejar las variables afectadas sin clasificar. No confundir ausencia de información con un solo progenitor.
5. **Resultados binarios.** `bajo = promedio < 7.5`, `alto = promedio ≥ 9.0`. Entre 7.5 inclusive y 9.0 exclusivo ambos son falsos. El denominador de cada evento incluye a todos los alumnos válidos del grupo, también a los intermedios.

| Conjunto | Denominador y uso |
| --- | --- |
| P | Cohorte autorizada con identidad única, nota y sexo válidos. Mostrar pérdidas por carrera hasta esta etapa. |
| F | P con estructura clasificable. Descriptivos por estructura, Fisher y barras por carrera. |
| I | P con ingreso clasificable. Descriptivos por ingreso. |
| M | Intersección de F e I. Barras cruzadas por ingreso, modelos, sensibilidad, interacción y comparación de confusión. Mantener idénticas filas al quitar ingreso del modelo. |

Mostrar una tabla de depuración por carrera y total con seleccionados, elegibles de nuevo ingreso, identidad inválida, antecedente ausente o múltiple, nota inválida, sexo excluido, válidos P, faltantes familiares, ingresos sin clasificar y M. Asignar la primera causa excluyente en el orden del flujo. Los faltantes de estructura e ingreso pueden coincidir, por lo que el paso de P a M descuenta su unión una sola vez. Sin imputación automática.

Controles históricos del enunciado — 1,987 tras seleccionar carreras, 1,720 tras nota y sexo, 1,624 con ambos registros y 96 con uno. Comprobar la diferencia de 267 y la suma de 1,720 solo si las poblaciones coinciden. El informe debe explicar las discrepancias del corte actual sin fabricar recuentos por carrera.

### Ingreso familiar

- Elaborar la matriz de las 14 categorías originales en orden económico ascendente, con etiqueta de Atlas, mínimo, máximo, orden de 1 a 14, nivel inicial, nivel final, frecuencia y versión de la equivalencia. El adaptador reconoce las 14 etiquetas observadas en Atlas mediante la matriz v1 de [Familia](../../Panorama.Domain/Estudio/Familia.cs). No ordenarlos alfabéticamente ni deducir montos de la posición en el catálogo.
- Límites en pesos para los cuatro niveles iniciales — **hasta $3,000**, **$3,001–6,000**, **$6,001–10,000**, **más de $10,000**. Aplicar los cortes continuos ≤3000, >3000 y ≤6000, >6000 y ≤10000, >10000. Un máximo abierto solo se acepta con rango superior identificado.
- Si falta una equivalencia, es contradictoria o un rango cruza un límite, reportar el motivo y dejarlo sin clasificar hasta su validación. Si no hay ingresos utilizables, mantener el análisis en F y explicar qué resultados no son estimables.
- Propuesta reproducible para niveles pequeños — contar en M antes de observar los resultados. Mientras exista un nivel con menos de 30, tomar el menos poblado, desempatar por el de menor ingreso y unirlo al vecino adyacente con menor población. En empate preferir el inferior. Los extremos solo tienen un vecino. Recalcular y registrar cada unión con límites y tamaños antes y después. Usar la misma partición para todos los análisis de ese periodo, incluidas las sensibilidades. El mínimo se aplica al nivel total, no a cada cruce.
- Si queda un solo nivel, mostrar descriptivos disponibles y declarar que el contraste por ingreso y la interacción no son estimables. No renombrar un modelo reducido como modelo completo.

## Contrato estadístico

### Comparaciones crudas

Para cada grupo informar n, media aritmética de las notas válidas, numerador de cada evento, porcentaje e intervalo. Para k eventos en n alumnos, `p = k/n`, `z = 1.96`, `d = 1 + z²/n`. Calcular el [intervalo de Wilson al 95 %](https://www.itl.nist.gov/div898/handbook/prc/section2/prc241.htm) sin corrección de continuidad.

- Centro = `(p + z²/(2n)) / d`.
- Semiancho = `z × √(p(1−p)/n + z²/(4n²)) / d`.
- Mostrar 100 veces los extremos. Para n positivo con k = 0 o k = n conservar el intervalo de Wilson. Para n = 0 indicar «Sin datos».

Construir en F dos tablas 2×2, una por evento, con filas Ambos y Un solo progenitor y columnas evento y resto. Aplicar [Fisher bilateral](https://stat.ethz.ch/R-manual/R-devel/library/stats/html/fisher.test.html) con márgenes fijos y suma de probabilidades de tablas tan o menos probables que la observada. Mostrar la diferencia en puntos porcentuales «Un solo progenitor − Ambos», los conteos y p. Si falta un grupo o no hay variación del resultado, indicar «Sin contraste estimable».

### Regresión logística

Ajustar por máxima verosimilitud binomial en M, por separado para bajo y alto. Se permiten conteos de eventos y totales por combinación de predictores si reproducen el ajuste individual. No ajustar porcentajes redondeados ni dar el mismo peso a celdas de distinto tamaño.

```text
logit P(Y=1) = β₀ + βF · unSoloProgenitor
             + Σ βI,k · indicador(nivelIngreso = k)
             + βS · indicador(sexo = MUJER)
             + Σ βC,j · indicador(carrera = j)
```

Referencias propuestas — Ambos, nivel final de menor ingreso, Hombre e Ingeniería en Tecnologías de la Información e Innovación Digital. Ingreso y carrera son categóricos. Explicitar las referencias en tabla y gráfica. Si falta una referencia, advertirlo y no cambiar el contraste silenciosamente.

Para cada coeficiente estimable, mostrar `OR = exp(β)`, `IC95 % = exp(β ± 1.96 × EE)` y `p = 2 × (1 − Φ(|β/EE|))` por Wald bilateral. Registrar n, eventos, referencia, convergencia y advertencias. Excluir el intercepto del bosque. Una OR superior a uno expresa mayores momios del evento respecto de la referencia. Evitar traducirla directamente en un porcentaje de aumento de probabilidad.

### Interacción, sensibilidad y confusión

1. **Interacción.** Agregar los productos de estructura por cada indicador de ingreso. Comparar el modelo aditivo y el ampliado sobre las mismas observaciones mediante [razón de verosimilitudes](https://stat.ethz.ch/R-manual/R-devel/library/stats/html/anova.glm.html). Reportar `2 × (logL ampliado − logL base)`, diferencia de grados de libertad y p global. Priorizar bajo y presentar alto como secundario. Con p ≥ 0.05 informar «No se detectó evidencia suficiente de interacción». Con p < 0.05 presentar OR de estructura por nivel con IC calculado usando la covarianza del contraste.
2. **Sensibilidad.** Repetir porcentajes, Wilson, Fisher y modelo principal para `promedio < 7.0` y `promedio < 8.0`. Comparar con 7.5 en una tabla de tres filas con eventos, n, OR de estructura, IC y p. Mantener cohortes y niveles. Informar cambios de dirección, magnitud y precisión sin seleccionar el umbral con menor p.
3. **Confusión.** Comparar entre estructuras en M la media del orden original 1–14 y la distribución por nivel. Etiquetar el promedio como índice ordinal, sin expresarlo en pesos. Para cada evento contrastar la OR de estructura del modelo con sexo y carrera contra la del mismo modelo al agregar ingreso. Exponer ambos IC, p y n común. Registrar el cambio observado sin concluir causalidad.

Usar α bilateral de 0.05 para el contraste principal de estructura en bajo. Identificar los análisis restantes como secundarios o exploratorios. Comprobar variación del evento, rango de la matriz, separación completa o cuasicompleta, convergencia y errores estándar finitos. Ante fallo indicar «No estimable» y el motivo, conservando los descriptivos. No sustituir el ajuste por estimaciones infinitas, ceros o un modelo alternativo sin identificarlo.

Propuesta de presentación — redondear al final, mitades alejándose de cero. Medias de notas a tres decimales, porcentajes e intervalos porcentuales a uno, OR e IC a dos y p a tres, con «< 0.001» cuando corresponda. Comparar usando valores completos.

## Diseño y visualización

Aplicar [diseño SAMMVS](ui-design.md) y [frontend](frontend.md) siguiendo a Manager y Ranking. Reutilizar tipografía Roboto local, colores de tema, bordes, espaciado, foco visible y realce al pasar el puntero.

1. **Encabezado y filtros.** «Dirección académica», título «Académico y familiar», periodo, criterio de nuevo ingreso y alcance de cuatro carreras. Formulario `surface filters`. Botón «Ficha de cálculo e incidencias» para abrir un diálogo con poblaciones P, F, I y M, pérdidas por carrera, mapeo de ingresos, fusiones, referencias, advertencias y parámetros. Cerrar por botón o Escape y devolver el foco.
2. **Seis tarjetas de superficie.** En `manager-indicadores` y `surface metric manager-card`, mostrar alumnos válidos P, ambos registrados, un solo progenitor, % bajo en Ambos, % bajo en Un solo progenitor y diferencia en puntos porcentuales. Incluir denominadores y estado «Sin dato» cuando corresponda.
3. **Tabla resumen.** Dos secciones con filas por estructura y por nivel final de ingreso. Encabezados de grupo, n, media, bajo k/n y %, IC 95 % bajo, alto k/n y %, IC 95 % alto. Debajo, Fisher y diferencias para ambos eventos.
4. **Gráfica 1.** Barras agrupadas del porcentaje bajo por nivel de ingreso final en orden ascendente. Dos series según estructura con IC de Wilson y leyenda. Mostrar k/n al consultar. Diferenciar una combinación vacía de un cero observado.
5. **Gráfica 2.** Bosque del modelo elegido con OR, segmentos horizontales de IC, eje logarítmico positivo y línea vertical en 1. Etiquetas de contrastes y referencias. Acompañar de tabla con OR, límites y p. Identificar filas no estimables fuera del eje.
6. **Gráfica 3.** Barras agrupadas del porcentaje bajo por cada una de las cuatro carreras y estructura, en F. Usar la misma leyenda y escala porcentual desde cero que la gráfica 1. Mostrar el nombre completo en la tabla accesible.
7. **Paneles complementarios.** Interacción, sensibilidad y comparación con y sin ingreso en tarjetas `surface panel manager-card`. Explicar en lenguaje descriptivo el evento, el denominador y los límites de interpretación.

Usar Chart.js local y tablas HTML equivalentes para teclado y lector de pantalla. Compartir los mismos agregados entre tablas y gráficas. Apilar tarjetas en móvil, contener el desplazamiento horizontal dentro de cada panel, verificar 360 px y escritorio en temas claro y oscuro. Distinguir series también por formas o patrones.

**Skeleton cards obligatorias.** En la entrada inicial y al aplicar filtros, reservar las dimensiones de métricas, gráficas y tablas. Activar la espera en la vista de origen al navegar y el patrón `initial-loading` en destino. Durante la carga marcar `aria-busy`, anunciar «Cargando estudio académico y familiar» y respetar movimiento reducido. Limpiar al terminar, ante error y en `pageshow`. No usar demoras artificiales ni mostrar conteos ficticios. Sin JavaScript conservar navegación, envío GET y tablas legibles.

Distinguir sin matrícula, base válida vacía, información familiar incompleta, modelo no estimable y Atlas no disponible. En el último caso responder HTTP 503 con «Reintentar» preservando periodo y sin datos obsoletos. La ausencia de información de ingresos no debe ocultar los descriptivos familiares disponibles.

## Arquitectura y documentación obligatoria

Seguir la [arquitectura del monolito](architecture.md). Servicios en proceso, consulta de solo lectura, sin API adicional. Registrar dependencias en `Program.cs`. Los nombres siguientes definen responsabilidades propuestas, excepto los nombres MVC solicitados que son obligatorios.

**Cada función y método nuevo o modificado** del flujo, incluidos privados, auxiliares, funciones locales, manejadores de eventos y pruebas, deberá quedar documentado junto a su implementación. Usar XML en C# y JSDoc en JavaScript. Para funciones Razor indicar responsabilidad y contrato en comentario Razor o extraerlas al modelo de presentación. Incluir propósito, parámetros y unidades, retorno, nulos, supuestos, errores, cancelación y efectos cuando apliquen. Las rutinas estadísticas deben especificar fórmula, referencias, denominador, precisión y condiciones de no estimabilidad. Documentar también contratos, DTO, registros de dependencias y la finalidad de cada prueba. Evitar manejadores anónimos complejos sin documentación.

| Componente y método previsto | Entrada, salida y responsabilidad |
| --- | --- |
| MVC · `EstudioAcademico(periodo, ct)` | Validar solicitud, delegar, traducir estados HTTP y devolver explícitamente la vista `estudio`. |
| MVC · `EstudioAcademicoViewModel.Crear(informe)` | Transformar agregados en tarjetas, series, tablas y mensajes con un único formato de presentación. |
| Application · `ConsultarEstudioAcademico.EjecutarAsync(periodo, ct)` | Resolver periodo y regla de cohorte, coordinar consulta y cálculos y devolver informe con denominadores, diagnósticos y versiones. |
| Infrastructure · `ResolverProgramasAsync(ct)` | Consultar los cuatro nombres exactos y devolver identificadores y faltantes desde Atlas. |
| Infrastructure · `LeerCohorteAsync(periodo, programas, criterio, ct)` | Filtrar, comprobar unicidad y cardinalidad de enlaces y proyectar datos mínimos e incidencias. Propagar cancelación. |
| Domain · `ValidarPromedio(valor)`, `NormalizarSexo(valor)`, `ClasificarResultado(nota, corte)` | Devolver nota y sexo admitidos o causa de exclusión, y banderas de evento sin redondeo previo. |
| Domain · `TieneRegistro(nombre)`, `ClasificarEstructura(padre, madre)` | Normalizar y contar letras, devolver presencia y categoría o indeterminación. Descartar los nombres tras derivar la presencia. |
| Domain · `ClasificarIngreso(categoria, matriz)`, `FusionarNiveles(conteos)` | Resolver orden y nivel, validar límites y devolver partición final y bitácora de fusiones. |
| Application · `ConstruirPoblaciones(registros)`, `ConciliarPerdidas(poblaciones)` | Crear P, F, I y M y conciliar conteos únicos por carrera sin exponer registros individuales. |
| Domain · `Resumir(grupos, evento)`, `CalcularWilson(k, n)`, `FisherBilateral(tabla)` | Calcular conteos, medias, proporciones, IC y prueba exacta con estados de ausencia de datos. |
| Application · `ConstruirMatriz(poblacion, especificacion)`, `AjustarLogistica(matriz, evento, ct)` | Aplicar referencias y pesos, ejecutar el motor estadístico mediante contrato interno y devolver coeficientes, covarianza, log-verosimilitud y diagnóstico. Encapsular la biblioteca elegida en Infrastructure. |
| Domain · `EstimarContraste(ajuste, vector)`, `ProbarInteraccion(base, ampliado)` | Transformar contrastes en OR, IC y p, y comparar modelos anidados con la misma muestra. |
| Application · `EvaluarSensibilidad(poblaciones, cortes, ct)`, `CompararAjustes(muestra, ct)` | Repetir cortes y ajustes con filas constantes y construir tablas de sensibilidad y confusión. |
| JS · `inicializarEstudio()`, `actualizarCarga(activa)`, `abrirFicha()`, `cerrarFicha()` | Conectar controles, estados, foco, restauración de navegación y accesibilidad. |
| JS · `dibujarBarras(contenedor, series)`, `dibujarBosque(contrastes)`, `dibujarIntervalos(grafica)`, `cambiarEvento(evento)`, `actualizarTema()`, `destruirGraficas()` | Renderizar datos calculados en servidor, mantener escalas, actualizar tablas y destruir instancias previas sin duplicar eventos. |

Los nombres y matrículas permanecen en el límite de lectura y depuración del servidor. Nunca enviarlos en HTML, JSON, atributos, mensajes de error, registros o telemetría. Transferir solo agregados a la vista. Confirmar permisos del actor y reglas institucionales de divulgación de celdas pequeñas antes de publicar. El umbral de 30 para fusionar ingresos tiene finalidad analítica.

## Ejemplo sintético resuelto

Construir 32 estratos por estructura cruzando cuatro niveles, dos sexos y cuatro carreras. Cada estrato tiene diez alumnos por estructura. Para Ambos usar dos notas de 6.9, seis de 8 y dos de 9. Para Un solo progenitor usar cuatro de 6.9, cuatro de 8 y dos de 9. Todos son válidos, con ingresos conocidos. P = F = I = M = 640. Cada nivel tiene 160 alumnos.

| Grupo | n | Media | Bajo | Wilson 95 % bajo | Alto |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ambos | 320 | 7.980 | 64/320 = 20.0 % | 16.0–24.7 % | 20.0 % |
| Un solo progenitor | 320 | 7.760 | 128/320 = 40.0 % | 34.8–45.5 % | 20.0 % |

Diferencia baja = +20.0 puntos porcentuales. Fisher bilateral para bajo con filas (64, 256) y (128, 192) da p < 0.001. OR baja = (128/192)/(64/256) = 2.666667. Al estar balanceadas las covariables y repetirse las tasas dentro de cada estrato, el ajuste conserva OR = 2.67 e IC Wald 95 % de 1.87 a 3.80. Para alto, OR = 1.00. La interacción no mejora la verosimilitud. Los cortes estrictos de 7.0 y 8.0 producen aquí los mismos eventos que 7.5.

## Criterios de aceptación

| ID | Verificación y resultado esperado |
| --- | --- |
| CA-04-01 | MVC. Desde Manager abrir «Academico-Familiar» con y sin JavaScript. Verificar controlador, GET, vista exacta, periodo, navegación activa, retorno y rechazo de periodo ajeno. |
| CA-04-02 | Integración MongoDB. Añadir una quinta carrera con descripción coincidente, una variante de nombre y otro periodo. Ninguno interviene en la cohorte autorizada. Sin regla de nuevo ingreso, el informe advierte que falta validación. |
| CA-04-03 | Unitarias. Probar vacío, 0, 0.01, 7.0, 7.5, 8.0, 9.0, 10, 10.01 y texto erróneo. Verificar umbrales estrictos, sexo normalizado, exclusión de Otro y pérdidas por carrera sin duplicar. |
| CA-04-04 | Unitarias. «Án-gel» tiene cinco letras y «Ángela» seis. Probar signos, acentos, todos los marcadores, solo padre, solo madre, ambos, ninguno y múltiples documentos familiares. |
| CA-04-05 | Unitarias. Probar 3000, 3001, 6000, 6001, 10000 y 10001, límites abiertos y faltantes. Con conteos [40, 29, 70, 30] obtener [69, 70, 30] y documentar la unión. |
| CA-04-06 | Integración. Conciliar P, F, I y M por carrera. Un alumno con estructura válida e ingreso desconocido permanece en F y queda fuera de M. Verificar que faltantes coincidentes no se descuentan dos veces. |
| CA-04-07 | Estadística. Reproducir el ejemplo, Wilson para cero y todos los eventos y Fisher bilateral. Comparar con una implementación independiente usando datos sintéticos, tolerancia absoluta de 10⁻⁶ antes del redondeo para probabilidades y coeficientes convergentes. |
| CA-04-08 | Estadística. Verificar referencias, OR e IC para bajo y alto. Añadir escenarios con interacción conocida, separación, covariable constante y ausencia de eventos. Mostrar diagnósticos sin estimaciones engañosas. |
| CA-04-09 | Estadística. Verificar cortes 7.0, 7.5 y 8.0 y la comparación con y sin ingreso sobre M idéntica. Probar una base adicional donde sí cambien los eventos. |
| CA-04-10 | E2E. Comparar tarjetas, tablas y tres gráficas con los mismos agregados. Verificar intervalos, eje logarítmico, referencia en 1 y cambio de evento y periodo. |
| CA-04-11 | E2E. Comprobar esqueletos con carga lenta, limpieza al volver, foco del modal, Escape, teclado, temas, movimiento reducido, escritorio y 360 px. |
| CA-04-12 | Seguridad e integración. Atlas caído devuelve 503 y reintento. Distinguir vacíos y ajustes fallidos. Ninguna escritura ni datos personales en respuestas o logs. |
| CA-04-13 | Revisión técnica. Verificar comentarios XML, JSDoc y contratos de todas las funciones del flujo, incluidas auxiliares y pruebas, contra las reglas de esta especificación. |

## Tareas y trazabilidad

| Tarea CU-04 | Responsable | Dependencia | Evidencia requerida |
| --- | --- | --- | --- |
| T-04-01 Validar cohorte, rangos y acceso a agregados | Dirección escolar y académica | Catálogo Atlas | CA-04-02, 05, 12 · regla y matriz aprobadas |
| T-04-02 Consultar y depurar datos de solo lectura | Infrastructure y Domain | T-04-01 | CA-04-02 a CA-04-06 · réplica aislada y pruebas unitarias |
| T-04-03 Implementar descriptivos y motor estadístico | Domain, Application e Infrastructure | T-04-02 | CA-04-07 a CA-04-09 · comparación independiente y casos degenerados |
| T-04-04 Implementar enlace, controlador, vista, tarjetas y gráficas | MVC | T-04-03 | CA-04-01, 10, 11 · pruebas MVC y capturas |
| T-04-05 Revisar privacidad, documentación y resultados | QA y Dirección académica | T-04-04 | CA-04-01 a CA-04-13 · evidencias por criterio y conciliación institucional |

## Implementación y operación

- [Acción EstudioAcademico](../Controllers/BahilleratosManagerController.cs) y [vista estudio](../Views/BahilleratosManager/estudio.cshtml). La consulta de [Atlas](../../Panorama.Infrastructure/Estudio/FuenteEstudioAtlas.cs) es de solo lectura y el [caso de uso](../../Panorama.Application/Estudio/ConsultarEstudioAcademico.cs) produce agregados. El [motor CU-04 v1](../../Panorama.Infrastructure/Estudio/MotorLogistico.cs) utiliza Newton con reducción de paso, hasta 60 iteraciones y tolerancia de 10⁻⁹ para el incremento de coeficientes.
- Sin configuración el informe usa todos los cuatrimestres del periodo y muestra una advertencia de análisis preliminar. No se identificó un campo `nuevoIngreso` en los 6,751 registros del periodo en Atlas. En las cuatro carreras se observaron 880 estudiantes de primer cuatrimestre antes de la depuración.
- Definir la clave de configuración `EstudioAcademico:Cohortes:2026-3` por periodo solo tras el acuerdo institucional. `PrimerCuatrimestre` limita la muestra al cuatrimestre 1 y lo rotula como aproximación. `Certificada` identifica un corte previamente certificado como compuesto íntegramente por alumnos de nuevo ingreso. No habilitar esa opción para un corte mixto. Un valor desconocido mantiene el estado preliminar.
- Conciliación en Atlas, periodo 2026-3, alcance preliminar. De 1,977 registros en cuatro programas, 1,705 cumplieron las reglas de P, F, I y M. Ambos registrados sumó 1,610 (11.2 % bajo) y un solo progenitor 95 (17.9 % bajo). Ambos modelos principales fueron estimables. La base actual difiere de las cifras de referencia. Los valores se calculan en cada solicitud.
- Conforme a la [estrategia de pruebas](testing.md), ejecutar `dotnet test Analisis.Academico.sln -m:1` con `SAMMVS_TEST_MONGO` apuntando a una réplica aislada. [Pruebas del estudio](../../Panorama.Tests/EstudioAcademicoTests.cs). En Edge con datos sintéticos a 1440 y 360 px se verificaron navegación, modal, teclado, temas, selección del evento, gráficas y tablas sin JavaScript. El ejemplo de 640 alumnos reprodujo 20.0 % y 40.0 % de promedios bajos y una OR ajustada de 2.67.
- Antes de publicar resultados como definitivos, validar la definición de nuevo ingreso, las referencias y las fusiones. El estudio se integra con el acceso existente de Manager. Queda por definir con la institución la autorización por rol y el umbral de divulgación para grupos pequeños.

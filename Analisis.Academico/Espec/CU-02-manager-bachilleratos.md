# CU-02 · Manager de bachilleratos

**Estado:** implementado y verificado en main. **Actor:** Dirección académica. **Objetivo:** comparar el promedio general de egreso del bachillerato de procedencia de los estudiantes matriculados en un periodo. **Resultado:** una gráfica de barras verticales y una tabla ordenada que muestran tanto la calificación media como el número de estudiantes que la sustentan.

## Entrada y flujo MVC

Desde la navegación de SAMMVS, «Bachilleratos» abre la vista `Manager` de `BahilleratosManagerController`. La acción es `GET /BahilleratosManager/Manager?periodo=2026-3`. Ofrecer los periodos publicados y seleccionar inicialmente el más reciente. Mostrar el periodo sobre los resultados. Al cambiarlo, actualizar la URL, la gráfica y la tabla en conjunto. El caso usa exclusivamente la matrícula del periodo inscrita en las cuatro carreras autorizadas. P-130 sigue pendiente.

## Contrato del indicador

1. En `uttt_mixto_vs`, seleccionar `alumnos.periodoEscolar` y unir `alumnos._id` con `datos_bachillerato.alumnoId`. Resolver `especialidadBachilleratoId` contra `especialidades_bachillerato._id`.
2. Agrupar por escuela, municipio, estado y país, normalizando mayúsculas y espacios para comparar. Esta clave propuesta permite reunir las distintas áreas y tipos registrados para una escuela y distinguir escuelas homónimas de localidades diferentes. Mostrar el nombre y la ubicación del catálogo. Conservar como desconocidos los componentes geográficos ausentes.
3. Cada matrícula aporta una sola nota numérica de `datos_bachillerato.promedioGeneral` entre 0 y 10 inclusive. Conservar el cero. Excluir notas ausentes o fuera de escala, referencias sin escuela y matrículas con más de un registro de bachillerato ambiguo. Informar por separado cuántas matrículas quedaron fuera del cálculo, contadas una sola vez.
4. **Promedio por escuela = suma de notas válidas ÷ número de matrículas con nota válida.** Mostrar escuelas con al menos una nota válida. Ordenar por la media sin redondear, de mayor a menor. Para empates, ordenar por nombre y después por ubicación. Presentar dos decimales con redondeo de mitades hacia arriba.
5. El controlador solicita el resultado a Application. Infrastructure realiza la consulta de lectura y la agregación en MongoDB. Razor y Chart.js consumen la misma lista ordenada de escuela, ubicación, promedio y número de estudiantes. Entregar al navegador únicamente agregados.

## Presentación

- Usar tarjetas de superficie SAMMVS para la gráfica y la tabla, con tipografía Roboto local, borde y realce sutil, contraste en ambos temas y dimensiones reservadas durante la carga. Los skeleton cards deben corresponder a la espera real, anunciar el estado de carga y respetar movimiento reducido.
- En la gráfica Chart.js, dibujar una barra vertical por escuela, de izquierda a derecha según el orden calculado. Eje Y fijo de 0 a 10, eje X por bachillerato. Al consultar una barra, mostrar nombre completo, ubicación, promedio y número de estudiantes.
- En la tabla «Promedios por bachillerato», presentar Bachillerato, Ubicación, Estudiantes con promedio y Promedio (0–10). Usar encabezados semánticos, filas alternadas, cifras alineadas y dos decimales. Para listas extensas, paginar gráfica y tabla juntas en bloques de 20 sobre el orden global e indicar el intervalo visible.
- En móvil, apilar las tarjetas y contener el desplazamiento horizontal dentro de la gráfica o la tabla. La tabla debe permitir consultar los valores con teclado y lector de pantalla. Para un periodo sin notas válidas, mostrar «Sin promedios disponibles para este periodo». Si Atlas falla, mostrar el estado de error con opción de reintento.

## Criterios de aceptación

| ID | Comprobación |
| --- | --- |
| CA-02-01 | Prueba unitaria. Para Norte con notas 8, 10 y una ausente, y Sur con 9.5, Sur aparece primero con 9.50 (1 estudiante) y Norte después con 9.00 (2). Una escuela con una única nota de 0 aparece con 0.00. |
| CA-02-02 | Integración. Dos especialidades de la misma escuela y localidad se combinan. Una homónima de otro municipio queda separada. Una matrícula de otro periodo queda fuera de la población. Verificar exclusiones y empates con datos sintéticos. |
| CA-02-03 | MVC/E2E. Abrir Manager, cambiar de periodo y recorrer dos páginas con más de 20 escuelas. Comparar nombres, orden, cantidades y promedios entre barras y filas, incluidos los extremos de cada página. |
| CA-02-04 | E2E. Verificar barras verticales, eje de 0 a 10, esqueletos durante la espera, estados vacío y error, temas claro y oscuro y navegación por teclado a 360 px y en escritorio. |
| CA-02-05 | Seguridad. La respuesta solo expone agregados y la consulta no modifica las colecciones. Los errores de conexión no muestran credenciales ni datos personales. |

Aplicar la [línea de diseño](ui-design.md), la [arquitectura del monolito](architecture.md) y la [estrategia de pruebas](testing.md).

## Filtros, tarjetas y extremos

Resolver las siguientes carreras por nombre en programas_educativos y filtrar alumnos.programaEducativoId antes de calcular cualquier cifra. La opción inicial reúne las cuatro. El operador puede elegir una carrera y filtrar por plantel y ubicación.

- INGENIERÍA EN TECNOLOGÍAS DE LA INFORMACIÓN E INNOVACIÓN DIGITAL
- LICENCIATURA EN ADMINISTRACIÓN
- LICENCIATURA EN CONTADURÍA
- LICENCIATURA EN NEGOCIOS Y MERCADOTECNIA

| Criterio | Resultado verificable |
| --- | --- |
| CA-02-06 | La tabla y las barras incluyen solo el periodo y las carreras permitidas. Un programa de nombre parecido o una matrícula sin referencia válida queda fuera de la población. |
| CA-02-07 | Al elegir un plantel, seis tarjetas muestran la mayor y la menor nota individual válida, el total de matrículas asociadas, la media de edades registradas (un decimal), hombres y mujeres. El total incluye estudiantes sin nota, sin edad o con otro sexo. Sin notas o edades válidas, el indicador correspondiente dice «Sin dato». Un plantel sin notas sigue disponible para consultar su perfil. |
| CA-02-08 | En la tabla se destacan todos los empates en el mayor promedio con verde y flecha ascendente, y en el menor con rojo y flecha descendente. Los extremos corresponden a la carrera o conjunto de carreras y periodo, antes de paginar o seleccionar plantel. Si todas las medias son iguales, la presentación es neutra. Los símbolos incluyen explicación textual accesible. |

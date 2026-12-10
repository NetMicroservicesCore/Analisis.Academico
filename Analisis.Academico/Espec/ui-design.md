# Diseño del dashboard de Análisis Académico

Esta guía define la presentación del [CU-00](requirements.md). La lectura comienza por las cifras del programa y termina en los detalles que explican el resultado.

## Composición de la vista

| Orden | Presentación | Decisión que apoya |
| --- | --- | --- |
| 1 | Encabezado con programa, cuatrimestre, filtros etiquetados, fuente, fecha de corte y selector de tema. En el prototipo, mostrar «Datos de demostración». | Confirmar qué población y periodo se están consultando. |
| 2 | Tarjetas de superficie para inicio, conclusión, acreditación completa, una o dos no acreditadas, bajas y no continuidad. Incluir cifra principal, unidad y desglose por mujeres y hombres. | Localizar el indicador que requiere atención. |
| 3 | Barras horizontales por motivo, con vistas diferenciadas para bajas y no continuidad. Usar etiquetas directas y mostrar los conteos por sexo. | Identificar las causas más frecuentes entre las registradas. |
| 4 | Panel de perfil con selector de dimensión. Para origen, elegir estado y leer municipios; para edad y año de egreso, conservar el orden natural. | Entender la composición de la población seleccionada. |
| 5 | Comparación por asignatura y resumen por grupo, con una tabla equivalente. Identificar escala, unidad y población. | Localizar diferencias de aprovechamiento e interpretar su magnitud. |

## Superficies, interacción y temas

- Definir colores de fondo, superficie, texto, borde y acento mediante variables CSS para los temas claro y oscuro. Aplicar inicialmente la preferencia del sistema y conservar la elección manual en el navegador.
- Usar superficies con borde fino, separación consistente y cifras alineadas. Al pasar el puntero sobre cada tarjeta, iluminar su borde con el color de acento sin desplazar el contenido. Usar foco visible para controles y realce de la tarjeta cuando contiene el foco. En pantallas táctiles, toda cifra y acción debe estar disponible sin pasar el puntero.
- Durante una espera real, usar tarjetas esqueleto (skeleton cards) con las dimensiones finales. Anunciar la carga, ocultar el esqueleto a los lectores de pantalla y respetar la preferencia de movimiento reducido. Al finalizar, sustituirlo por contenido, estado vacío o error.
- En móvil, apilar las tarjetas y permitir que las tablas anchas se desplacen dentro de su contenedor. Verificar la lectura a 360 px y en escritorio. En ambos temas, comprobar contraste de texto y controles, navegación con teclado y lectura de gráficos mediante etiquetas y una alternativa textual.

## Recursos entregados con la aplicación

- Instalar la familia Roboto de Google Fonts en el proyecto y servir los archivos locales desde wwwroot mediante @font-face, con font-display: swap, fuente de respaldo y su licencia.
- Font Awesome es opcional. Si se adopta, distribuir los iconos utilizados y su licencia con el proyecto. Dar nombre accesible a los controles que solo tengan icono.
- Nombrar la hoja principal **main-css**. Mantener la fuente editable en `wwwroot/css/main-css.css` y generar `wwwroot/css/main-css.min.css` para producción. Cargar únicamente la variante correspondiente al entorno desde el layout.
- Tailwind CSS es opcional. Si se elige, compilar sus clases durante la construcción del paquete minificado. Verificar en el navegador que estilos, fuentes e iconos se sirven desde el proyecto sin solicitudes a CDN.

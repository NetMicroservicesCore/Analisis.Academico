# Carga de archivos mediante MVC

Se conserva el nombre de la plantilla para mantener las referencias existentes. La carga de archivos es una capacidad condicional y requiere un [requisito acordado](requirements.md).

Si se aprueba, especificar los formatos, tamaño máximo, permisos, política de conservación y respuesta ante archivos inválidos. Recibir la carga desde un formulario Razor multipart con antifalsificación y una acción MVC autorizada. Validar tamaño y contenido en servidor, generar el nombre de almacenamiento y mantener los archivos fuera del directorio público. La infraestructura realiza la escritura mediante un puerto de Application.

Definir limpieza tras fallos y almacenamiento compartido si hay varias réplicas. Verificar con datos sintéticos una carga válida y los rechazos por tamaño, formato y permiso. El límite debe aplicarse también al recibir el cuerpo de la solicitud.

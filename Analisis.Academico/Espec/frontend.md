# Presentación web

Usar ASP.NET Core MVC y vistas Razor del host existente. El navegador navega y envía formularios a acciones MVC. Cada controlador adapta la solicitud a un caso de uso y transforma el resultado en un modelo de vista.

- Diseñar cada pantalla desde los criterios del [requisito](requirements.md). Describir los estados con datos, sin resultados, de entrada inválida y de acceso restringido cuando apliquen.
- Usar modelos de entrada específicos con los campos editables. Validar en servidor, conservar los valores válidos al devolver la vista y asociar cada mensaje al campo correspondiente.
- Aplicar autorización en servidor. Proteger los formularios que cambian estado con antifalsificación. Tras una escritura satisfactoria, redirigir a una vista para evitar reenvíos por recarga.
- Mantener las reglas académicas en las bibliotecas del módulo. Usar etiquetas accesibles, navegación por teclado y pruebas de navegador sobre los recorridos acordados en [testing.md](testing.md).

Para el dashboard ejecutivo del CU-00, aplicar la [guía de diseño](ui-design.md).

# Persistencia en el monolito modular

Aplicar esta guía cuando un [requisito](requirements.md) necesite leer o conservar datos. El proveedor y el ORM están pendientes de decisión.

1. Identificar el módulo propietario, las consultas, las escrituras y los volúmenes previstos. Especificar filtros de acceso y el orden de los resultados cuando exista paginación.
2. Definir en Application el puerto que necesita el caso de uso e implementarlo en Infrastructure. Devolver resultados propios del caso de uso. Mantener expresiones del ORM, conexiones y consultas diferidas dentro del adaptador.
3. Para cada escritura, definir atomicidad, restricciones de integridad y, si procede, detección de concurrencia y efecto de reintentar la operación. Versionar los cambios de esquema con el módulo que posee los datos.
4. Si se adopta EF Core, usar proyecciones para lecturas y validar consultas y migraciones con el proveedor elegido. Para cuellos de botella medidos, consultar [la guía de consultas EF Core](optimizing-ef-core-queries.md).
5. Verificar persistencia, rollback y restricciones relevantes según [testing.md](testing.md). Utilizar datos sintéticos y omitir información académica identificable de los registros de diagnóstico.

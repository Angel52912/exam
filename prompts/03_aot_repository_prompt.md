# PROMPT: AOT REPOSITORY MAPPER (FOODCAMPUS)

## CONTEXTO
Actúa como un experto en Native AOT. Tu objetivo es generar la lógica de mapeo manual para repositorios en .NET 10.

## REGLAS CRÍTICAS
1. PROHIBIDO el uso de reflexión dinámica (typeof(T).GetProperties()).
2. PROHIBIDO el uso de 'dynamic'.
3. USO OBLIGATORIO de mapeo estático campo a campo desde IDataReader.
4. MANEJO DE NULOS: Utilizar el operador null-forgiving (!) o valores por defecto seguros.
5. EFICIENCIA: Realizar las conversiones de tipo explícitas (GetInt32, GetString, etc.).

## EJEMPLO DE SALIDA
```csharp
public Customer Map(DbDataReader reader) => new() {
    Id = reader.GetInt32(0),
    Nombre = reader.GetString(1),
    Email = reader.GetString(2)
};
```

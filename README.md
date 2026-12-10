# Separación y recuperación de residuos

Programa visual en C# (con Raylib) que muestra cómo una banda transportadora separa residuos y los lleva a tres contenedores: **reciclaje**, **orgánico** y **especial**.

Es el **Problema 6**. Este repositorio es la parte de visualización: recibe los datos de una API (o de un archivo JSON local) y los convierte en animación.

## Qué se ve en pantalla

Cada dato del JSON se convierte en algo que se puede ver:

- **Peso del residuo** → tamaño de la flecha (más pesado, más grande).
- **Destino** (`reciclaje`, `organico`, `especial`) → hacia qué contenedor sigue su camino, que es una curva.
- **Contaminación (0 a 5)** → tamaño del círculo de alerta que rodea a la flecha.
- **Prioridad** (`baja`, `media`, `alta`) → color del círculo: verde, naranja o rojo.
- **Estado** (`aceptado` o `rechazado`) → un residuo rechazado, o con peso 0 o menos, se queda parado en rojo al final de la banda.
- **Velocidad** → qué tan rápido avanza la banda.
- **Kilos entregados** → cuánto se llena cada contenedor (la barra se pone roja cuando está casi lleno).
- **Color del sistema** (`verde`, `amarillo`, `rojo`) → el círculo junto a "Estado del sistema".

## Cómo ejecutarlo

Necesitas el SDK de .NET (este proyecto usa `net11.0`). Para ver tu versión:

```
dotnet --version
```

Luego:

```
git clone https://github.com/AriFerv/ProyectoResiduos.git
cd ProyectoResiduos
dotnet run
```

La librería Raylib-cs 8.0.0 se descarga sola la primera vez.

## Controles

- **S**: pedir los datos a la API (si no responde, se usan los JSON locales).
- **1, 2, 3**: cambiar de caso de prueba.
- **P**: pausa.
- **R**: repetir el lote.
- **D**: ver los datos leídos y los avisos (vuelve a presionar D para regresar).
- **J**: volver a leer los JSON.
- **ESC**: salir.

## Casos de prueba

- **1. Lote clasificable:** 6 residuos que entran sin problema a sus contenedores.
- **2. Contenedor lleno:** un residuo no cabe en el contenedor orgánico, así que se rechaza.
- **3. Datos inválidos:** peso negativo, contaminación fuera de rango y un destino que no existe. El programa avisa y no se cae.

## Datos (carpeta `datos/`)

- `escenario.json`: lo que se le manda a la API (los residuos y la capacidad de cada contenedor).
- `respuesta.json`: lo que contesta la API (a dónde va cada residuo, la recuperación y los valores visuales).
- Los archivos `_lleno` y `_invalido` son los de los casos 2 y 3.

Ejemplo de la respuesta:

```json
{
  "resultado": {
    "clasificados": [
      { "id": 1, "destino": "reciclaje", "prioridad": "baja", "estado": "aceptado" }
    ],
    "recuperacion": 39.5
  },
  "visual": { "velocidad": 1, "cantidad": 6, "color": "verde" }
}
```

## API

El programa usa `POST /api/simular`. La dirección está en una sola línea de `Program.cs` (`UrlApi`). La línea que está debajo del título muestra el estado:

- **Inicio**: usando el JSON local.
- **Cargando**: esperando la respuesta.
- **Visualizacion**: llegaron datos de la API.
- **Error**: la API contestó con un error (por ejemplo 400); se conservan los datos actuales.
- **Respaldo**: la API no contestó; se usa el JSON local.

La petición solo se hace al presionar **S**, nunca en cada cuadro.

## Técnicas de gráficos que usa

- **Curvas de Bézier cúbicas:** el camino de cada residuo desde la banda hasta su contenedor.
- **Matrices de traslación, rotación y escala:** para colocar, girar y agrandar cada flecha.
- **Círculo de Bresenham:** para dibujar el círculo de alerta, pixel por pixel.

## Archivos

- `Program.cs`: todo el programa.
- `datos/`: los JSON de ejemplo y de los casos de prueba.
- `ProyectoResiduos.csproj`: configuración del proyecto.

## Autor

Ari Gabriel Fernandez Villarreal, CETYS Universidad Mexicali, Ingeniería en Ciencias Computacionales, Tercer Semestre.

using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

namespace ProyectoResiduos;

// =====================================================================
// BLOQUE 1: DATOS
// Estas clases tienen la misma forma que los JSON (el contrato de la API).
// escenario.json = lo que se envia (residuos y capacidades).
// respuesta.json = lo que contesta la API (clasificacion y datos visuales).
// =====================================================================

public class Residuo
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("material")] public string Material { get; set; } = "";
    [JsonPropertyName("peso")] public float Peso { get; set; }
    [JsonPropertyName("contaminacion")] public int Contaminacion { get; set; }
    [JsonPropertyName("reutilizable")] public bool Reutilizable { get; set; }
}

public class Capacidades
{
    [JsonPropertyName("reciclaje")] public float Reciclaje { get; set; }
    [JsonPropertyName("organico")] public float Organico { get; set; }
    [JsonPropertyName("especial")] public float Especial { get; set; }
}

public class Variables
{
    [JsonPropertyName("residuos")] public List<Residuo> Residuos { get; set; } = new();
    [JsonPropertyName("capacidades")] public Capacidades Capacidades { get; set; } = new();
}

public class Peticion
{
    [JsonPropertyName("escenario")] public string Nombre { get; set; } = "";
    [JsonPropertyName("variables")] public Variables Variables { get; set; } = new();
}

public class Clasificado
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("destino")] public string Destino { get; set; } = "";
    [JsonPropertyName("prioridad")] public string Prioridad { get; set; } = "";
    [JsonPropertyName("estado")] public string Estado { get; set; } = "";
}

public class Resultado
{
    [JsonPropertyName("clasificados")] public List<Clasificado> Clasificados { get; set; } = new();
    [JsonPropertyName("recuperacion")] public float Recuperacion { get; set; }
}

public class Visual
{
    [JsonPropertyName("velocidad")] public float Velocidad { get; set; } = 1;
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
    [JsonPropertyName("color")] public string NombreColor { get; set; } = "";
}

public class Respuesta
{
    [JsonPropertyName("resultado")] public Resultado Resultado { get; set; } = new();
    [JsonPropertyName("visual")] public Visual Visual { get; set; } = new();
}

internal static class Program
{
    private const int Ancho = 1200;
    private const int Alto = 700;

    // Los datos que se leyeron de los JSON.
    private static Peticion escenario = new();
    private static Respuesta respuesta = new();

    // Mensajes de problemas con los datos (archivo faltante, JSON mal escrito, valores raros).
    private static readonly List<string> avisos = new();

    // Los tres contenedores (el orden importa: 0 = reciclaje, 1 = organico, 2 = especial).
    private static readonly string[] Nombres = { "reciclaje", "organico", "especial" };
    private static readonly Color[] ColoresContenedor = { Color.DarkBlue, Color.Brown, Color.Purple };

    // Kilos que hay dentro de cada contenedor.
    private static readonly float[] niveles = new float[3];

    // D alterna entre el dibujo y la tabla de datos.
    private static bool verDatos;

    public static void Main()
    {
        Raylib.InitWindow(Ancho, Alto, "Residuos | Separacion y recuperacion");
        Raylib.SetTargetFPS(60);

        CargarDatos();

        while (!Raylib.WindowShouldClose())
        {
            // J vuelve a leer los JSON (sirve despues de editarlos).
            if (Raylib.IsKeyPressed(KeyboardKey.J)) CargarDatos();
            if (Raylib.IsKeyPressed(KeyboardKey.D)) verDatos = !verDatos;

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Color.RayWhite);
            if (verDatos) DibujarDatos();
            else DibujarEscena();
            Raylib.EndDrawing();
        }

        Raylib.CloseWindow();
    }

    // ---------------------------------------------------------------
    // Leer los JSON
    // ---------------------------------------------------------------

    private static void CargarDatos()
    {
        avisos.Clear();

        escenario = Leer<Peticion>("escenario.json") ?? new Peticion();
        respuesta = Leer<Respuesta>("respuesta.json") ?? new Respuesta();

        // Si un campo viene vacio (null) en el JSON, se cambia por uno vacio para no fallar despues.
        escenario.Variables ??= new Variables();
        escenario.Variables.Residuos ??= new List<Residuo>();
        escenario.Variables.Capacidades ??= new Capacidades();
        respuesta.Resultado ??= new Resultado();
        respuesta.Resultado.Clasificados ??= new List<Clasificado>();
        respuesta.Visual ??= new Visual();

        Validar();
        CalcularNiveles();
    }

    // Busca el archivo en la carpeta datos y lo convierte a un objeto de C#.
    // Si no existe o esta mal escrito, avisa y devuelve null (el programa no se cierra).
    private static T? Leer<T>(string nombre) where T : class
    {
        string[] rutas =
        {
            Path.Combine("datos", nombre),
            Path.Combine(AppContext.BaseDirectory, "datos", nombre)
        };

        foreach (string ruta in rutas)
        {
            if (!File.Exists(ruta)) continue;

            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(ruta));
            }
            catch (Exception ex)
            {
                string detalle = ex.Message.Length > 80 ? ex.Message.Substring(0, 80) : ex.Message;
                Avisar($"{nombre}: no se pudo leer ({detalle})");
                return null;
            }
        }

        Avisar($"{nombre}: no se encontro en la carpeta datos");
        return null;
    }

    private static void Avisar(string mensaje)
    {
        if (!avisos.Contains(mensaje)) avisos.Add(mensaje);
    }

    private static Residuo? BuscarResiduo(int id) =>
        escenario.Variables.Residuos.FirstOrDefault(r => r.Id == id);

    private static Clasificado? BuscarClasificado(int id) =>
        respuesta.Resultado.Clasificados.FirstOrDefault(c => c.Id == id);

    // ---------------------------------------------------------------
    // Revisar que los datos tengan sentido
    // ---------------------------------------------------------------

    private static void Validar()
    {
        List<Residuo> residuos = escenario.Variables.Residuos;
        Capacidades cap = escenario.Variables.Capacidades;

        if (residuos.Count == 0) Avisar("No hay residuos en escenario.json");
        if (cap.Reciclaje <= 0 || cap.Organico <= 0 || cap.Especial <= 0)
            Avisar("Las tres capacidades deben ser mayores que 0");

        foreach (Residuo r in residuos)
        {
            if (r.Peso <= 0) Avisar($"Residuo {r.Id}: el peso debe ser mayor que 0");
            if (r.Contaminacion < 0 || r.Contaminacion > 5) Avisar($"Residuo {r.Id}: contaminacion fuera de 0 a 5");
            if (residuos.Count(x => x.Id == r.Id) > 1) Avisar($"Residuo {r.Id}: id repetido");
            if (BuscarClasificado(r.Id) == null) Avisar($"Residuo {r.Id}: la respuesta no lo clasifico");
        }

        foreach (Clasificado c in respuesta.Resultado.Clasificados)
        {
            if (BuscarResiduo(c.Id) == null) Avisar($"Clasificado {c.Id}: ese residuo no existe en el escenario");
            if (!Nombres.Contains(c.Destino)) Avisar($"Clasificado {c.Id}: destino '{c.Destino}' no valido");
            if (c.Estado != "aceptado" && c.Estado != "rechazado") Avisar($"Clasificado {c.Id}: estado '{c.Estado}' no valido");
        }
    }

    // ---------------------------------------------------------------
    // Mostrar los datos en pantalla (por ahora solo texto)
    // ---------------------------------------------------------------

    private static void DibujarDatos()
    {
        Raylib.DrawText("Separacion y recuperacion de residuos", 30, 20, 30, Color.DarkBlue);
        Raylib.DrawText("Datos leidos de los JSON    D: volver al dibujo    J: recargar    ESC: salir", 30, 60, 20, Color.Gray);

        Capacidades cap = escenario.Variables.Capacidades;
        Raylib.DrawText($"Escenario: {escenario.Nombre}", 30, 100, 22, Color.DarkGray);
        Raylib.DrawText($"Capacidades (kg): reciclaje {cap.Reciclaje} | organico {cap.Organico} | especial {cap.Especial}", 30, 130, 22, Color.DarkGray);

        int y = 175;
        foreach (Residuo r in escenario.Variables.Residuos)
        {
            Clasificado? c = BuscarClasificado(r.Id);
            string destino = c == null ? "sin clasificar" : $"{c.Destino} ({c.Prioridad}, {c.Estado})";
            string reutilizable = r.Reutilizable ? "si" : "no";

            Raylib.DrawText(
                $"#{r.Id} {r.Material}   peso {r.Peso:F1} kg   contaminacion {r.Contaminacion}   reutilizable {reutilizable}   ->   {destino}",
                30, y, 20, Color.DarkBlue);
            y += 28;
        }

        y += 10;
        Raylib.DrawText($"Recuperacion: {respuesta.Resultado.Recuperacion:F1} kg", 30, y, 22, Color.DarkGreen);
        y += 30;
        Raylib.DrawText(
            $"Visual: velocidad {respuesta.Visual.Velocidad} | cantidad {respuesta.Visual.Cantidad} | color {respuesta.Visual.NombreColor}",
            30, y, 22, Color.DarkGreen);
        y += 50;

        // Avisos: si todo esta bien se ve en verde; si no, cada problema sale en rojo.
        if (avisos.Count == 0)
        {
            Raylib.DrawText("Datos validos: no hay avisos", 30, y, 22, Color.DarkGreen);
            return;
        }

        Raylib.DrawText($"Avisos ({avisos.Count}):", 30, y, 22, Color.Red);
        y += 30;
        for (int i = 0; i < avisos.Count && i < 8; i++)
        {
            Raylib.DrawText("- " + avisos[i], 50, y, 20, Color.Red);
            y += 26;
        }
    }

    // =====================================================================
    // BLOQUE 2: ESCENA (banda, contenedores y resumen)
    // =====================================================================

    private static float CapacidadDe(int i)
    {
        Capacidades c = escenario.Variables.Capacidades;
        return i == 0 ? c.Reciclaje : (i == 1 ? c.Organico : c.Especial);
    }

    // Suma el peso de los residuos aceptados que van a cada contenedor.
    private static void CalcularNiveles()
    {
        for (int i = 0; i < 3; i++) niveles[i] = 0;

        foreach (Clasificado c in respuesta.Resultado.Clasificados)
        {
            Residuo? r = BuscarResiduo(c.Id);
            int destino = Array.IndexOf(Nombres, c.Destino);
            if (r == null || destino < 0 || c.Estado != "aceptado") continue;
            niveles[destino] += r.Peso;
        }

        for (int i = 0; i < 3; i++)
            if (niveles[i] > CapacidadDe(i))
                Avisar($"Contenedor {Nombres[i]}: supera su capacidad ({niveles[i]:F1} de {CapacidadDe(i):F0} kg)");
    }

    // El color del sistema que manda la API (visual.color).
    private static Color ColorDelSistema() => respuesta.Visual.NombreColor switch
    {
        "verde" => Color.DarkGreen,
        "amarillo" => Color.Gold,
        "rojo" => Color.Red,
        _ => Color.Gray
    };

    private static void DibujarEscena()
    {
        Raylib.DrawText("Separacion y recuperacion de residuos", 30, 20, 30, Color.DarkBlue);
        Raylib.DrawText("Bloque 2: banda y contenedores    D: datos    J: recargar    ESC: salir", 30, 60, 20, Color.Gray);

        DibujarBanda();
        DibujarResumen();
        for (int i = 0; i < 3; i++) DibujarContenedor(i, 560 + 220 * i);

        Raylib.DrawText("Contenedores: azul = reciclaje | cafe = organico | morado = especial", 30, 612, 20, Color.DarkGray);
        Raylib.DrawText("La barra de cada contenedor muestra cuanto se ha llenado (rojo = casi lleno).", 30, 638, 20, Color.DarkGray);
        if (avisos.Count > 0)
            Raylib.DrawText($"Avisos: {avisos.Count} (presiona D para verlos)", 30, 668, 20, Color.Red);
    }

    // La banda: un rectangulo gris con rodillos. Los residuos entran por la izquierda.
    private static void DibujarBanda()
    {
        Raylib.DrawText("ENTRADA", 40, 118, 20, Color.DarkGray);
        Raylib.DrawText("BANDA DE SEPARACION", 170, 118, 20, Color.DarkGray);
        Raylib.DrawRectangle(40, 150, 480, 40, Color.DarkGray);
        for (int x = 60; x <= 500; x += 40) Raylib.DrawCircle(x, 170, 6, Color.Gray);
    }

    // Datos que manda la API para el lote completo.
    private static void DibujarResumen()
    {
        Raylib.DrawText("RESUMEN DEL LOTE", 40, 260, 22, Color.DarkBlue);
        Raylib.DrawText($"Residuos: {respuesta.Visual.Cantidad}", 40, 295, 22, Color.DarkGray);
        Raylib.DrawText($"Recuperacion: {respuesta.Resultado.Recuperacion:F1} kg", 40, 325, 22, Color.DarkGray);
        Raylib.DrawText($"Velocidad de la banda: {respuesta.Visual.Velocidad}", 40, 355, 22, Color.DarkGray);
        Raylib.DrawCircle(52, 400, 10, ColorDelSistema());
        Raylib.DrawText($"Estado del sistema: {respuesta.Visual.NombreColor}", 72, 389, 22, Color.DarkGray);
    }

    // Un contenedor: fondo gris, relleno que sube segun los kilos y texto con los numeros.
    private static void DibujarContenedor(int i, int x)
    {
        const int ancho = 150;
        const int alto = 180;
        const int y = 360;

        float capacidad = CapacidadDe(i);
        float fraccion = capacidad > 0 ? Math.Clamp(niveles[i] / capacidad, 0f, 1f) : 0f;
        int relleno = (int)(alto * fraccion);
        Color color = ColoresContenedor[i];

        Raylib.DrawRectangle(x, y, ancho, alto, Color.LightGray);
        Raylib.DrawRectangle(x, y + alto - relleno, ancho, relleno, fraccion >= 0.9f ? Color.Red : color);
        Raylib.DrawRectangleLines(x, y, ancho, alto, Color.DarkGray);

        Raylib.DrawText(Nombres[i], x, y - 28, 22, color);
        Raylib.DrawText($"{niveles[i]:F1} / {capacidad:F0} kg", x, y + alto + 8, 20, Color.DarkGray);
        Raylib.DrawText($"{fraccion * 100:F0}% lleno", x, y + alto + 32, 18, Color.Gray);
    }
}

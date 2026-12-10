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

    public static void Main()
    {
        Raylib.InitWindow(Ancho, Alto, "Residuos | Separacion y recuperacion");
        Raylib.SetTargetFPS(60);

        CargarDatos();

        while (!Raylib.WindowShouldClose())
        {
            // J vuelve a leer los JSON (sirve despues de editarlos).
            if (Raylib.IsKeyPressed(KeyboardKey.J)) CargarDatos();

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Color.RayWhite);
            DibujarDatos();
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

        string[] destinos = { "reciclaje", "organico", "especial" };
        foreach (Clasificado c in respuesta.Resultado.Clasificados)
        {
            if (BuscarResiduo(c.Id) == null) Avisar($"Clasificado {c.Id}: ese residuo no existe en el escenario");
            if (!destinos.Contains(c.Destino)) Avisar($"Clasificado {c.Id}: destino '{c.Destino}' no valido");
            if (c.Estado != "aceptado" && c.Estado != "rechazado") Avisar($"Clasificado {c.Id}: estado '{c.Estado}' no valido");
        }
    }

    // ---------------------------------------------------------------
    // Mostrar los datos en pantalla (por ahora solo texto)
    // ---------------------------------------------------------------

    private static void DibujarDatos()
    {
        Raylib.DrawText("Separacion y recuperacion de residuos", 30, 20, 30, Color.DarkBlue);
        Raylib.DrawText("Bloque 1: datos leidos de los JSON    J: recargar    ESC: salir", 30, 60, 20, Color.Gray);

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
}

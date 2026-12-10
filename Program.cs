using System.Numerics;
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

// Un residuo que viaja por la banda y la curva hasta su contenedor.
public class Item
{
    public Residuo Datos = new();   // los datos del residuo (peso, material...)
    public int Destino;             // 0 = reciclaje, 1 = organico, 2 = especial
    public float Inicio;            // segundo en que entra a la banda
    public float T;                 // avance: de 0 a 1 va por la banda, de 1 a 2 va por la curva
    public bool Entregado;
    public bool Rechazado;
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

    // Los residuos en movimiento, el reloj de la animacion y la pausa.
    private static readonly List<Item> items = new();
    private static float tiempo;
    private static bool pausa;

    // Por donde pasan los residuos: entran por la izquierda de la banda y salen por la derecha.
    private static readonly Vector2 EntradaBanda = new(60, 170);
    private static readonly Vector2 FinBanda = new(520, 170);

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
            if (Raylib.IsKeyPressed(KeyboardKey.P)) pausa = !pausa;
            if (Raylib.IsKeyPressed(KeyboardKey.R)) Reiniciar();

            if (!pausa) Actualizar(Raylib.GetFrameTime());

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
        RevisarCapacidades();
        Reiniciar();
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

    // Revisa de antemano si el total de un contenedor pasaria su capacidad.
    private static void RevisarCapacidades()
    {
        float[] total = new float[3];

        foreach (Clasificado c in respuesta.Resultado.Clasificados)
        {
            Residuo? r = BuscarResiduo(c.Id);
            int destino = Array.IndexOf(Nombres, c.Destino);
            if (r == null || destino < 0 || c.Estado != "aceptado") continue;
            total[destino] += r.Peso;
        }

        for (int i = 0; i < 3; i++)
            if (total[i] > CapacidadDe(i))
                Avisar($"Contenedor {Nombres[i]}: supera su capacidad ({total[i]:F1} de {CapacidadDe(i):F0} kg)");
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
        Raylib.DrawText("Bloque 3: residuos en movimiento    P: pausa    R: repetir    D: datos    J: recargar    ESC: salir", 30, 60, 20, Color.Gray);

        DibujarBanda();
        DibujarRutas();
        DibujarResumen();
        for (int i = 0; i < 3; i++) DibujarContenedor(i, 560 + 220 * i);
        DibujarResiduos();
        if (pausa) Raylib.DrawText("PAUSA", 1060, 20, 28, Color.Orange);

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

        int rechazados = items.Count(x => x.Rechazado);
        int entregados = items.Count(x => x.Entregado);
        int aceptados = items.Count - rechazados;
        Raylib.DrawText($"Entregados: {entregados} de {aceptados}", 40, 440, 22, Color.DarkGray);
        if (rechazados > 0) Raylib.DrawText($"Rechazados: {rechazados}", 40, 470, 22, Color.Red);
        if (aceptados > 0 && entregados == aceptados)
            Raylib.DrawText("Lote completo (R: repetir)", 40, 500, 22, Color.DarkGreen);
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

    // =====================================================================
    // BLOQUE 3: RESIDUOS EN MOVIMIENTO (banda + curva de Bezier)
    // =====================================================================

    // Deja todo como al inicio: contenedores vacios y los residuos esperando su turno.
    private static void Reiniciar()
    {
        items.Clear();
        for (int i = 0; i < 3; i++) niveles[i] = 0;
        tiempo = 0;

        int turno = 0;
        foreach (Residuo r in escenario.Variables.Residuos)
        {
            Clasificado? c = BuscarClasificado(r.Id);
            int destino = c == null ? -1 : Array.IndexOf(Nombres, c.Destino);
            if (c == null || destino < 0) continue;   // sin clasificar: no se dibuja (ya hay aviso)

            items.Add(new Item
            {
                Datos = r,
                Destino = destino,
                Inicio = turno * 1.5f,
                Rechazado = c.Estado == "rechazado"
            });
            turno++;
        }
    }

    // Se llama en cada cuadro: avanza el reloj y mueve cada residuo segun la velocidad de la API.
    private static void Actualizar(float dt)
    {
        tiempo += dt;
        float avance = respuesta.Visual.Velocidad * dt * 0.35f;

        foreach (Item it in items)
        {
            if (tiempo < it.Inicio || it.Entregado) continue;

            it.T += avance;
            if (it.Rechazado && it.T > 1f) it.T = 1f;   // un rechazado se queda al final de la banda

            if (it.T >= 2f)
            {
                it.Entregado = true;
                niveles[it.Destino] += it.Datos.Peso;     // al llegar, el contenedor se llena
            }
        }
    }

    // Los 4 puntos de la curva que lleva al contenedor: sale de la banda y llega por arriba.
    private static Vector2[] RutaA(int destino)
    {
        float xContenedor = 560 + 220 * destino + 75;
        Vector2 llegada = new(xContenedor, 360);
        return new[]
        {
            FinBanda,
            new Vector2(FinBanda.X + 100, FinBanda.Y),
            new Vector2(llegada.X, llegada.Y - 120),
            llegada
        };
    }

    // De Casteljau: seis Lerp, igual que en la practica de Bezier.
    private static Vector2 EvaluarBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        Vector2 a = Vector2.Lerp(p0, p1, t);
        Vector2 b = Vector2.Lerp(p1, p2, t);
        Vector2 c = Vector2.Lerp(p2, p3, t);
        Vector2 d = Vector2.Lerp(a, b, t);
        Vector2 e = Vector2.Lerp(b, c, t);
        return Vector2.Lerp(d, e, t);
    }

    // Donde esta el residuo ahora: en la banda (linea recta) o en la curva.
    private static Vector2 PosicionEnRuta(Item it)
    {
        if (it.T < 1f) return Vector2.Lerp(EntradaBanda, FinBanda, it.T);

        Vector2[] p = RutaA(it.Destino);
        return EvaluarBezier(p[0], p[1], p[2], p[3], it.T - 1f);
    }

    // Dibuja las tres rutas como lineas claras para que se vea por donde van.
    private static void DibujarRutas()
    {
        for (int i = 0; i < 3; i++)
        {
            Vector2[] p = RutaA(i);
            Vector2 anterior = p[0];
            for (int k = 1; k <= 40; k++)
            {
                float t = k / 40f;
                Vector2 actual = EvaluarBezier(p[0], p[1], p[2], p[3], t);
                Raylib.DrawLineEx(anterior, actual, 2f, Color.LightGray);
                anterior = actual;
            }
        }
    }

    // Por ahora cada residuo es un circulo del color de su contenedor (en el Bloque 4 pasa a usar matrices).
    private static void DibujarResiduos()
    {
        foreach (Item it in items)
        {
            if (tiempo < it.Inicio || it.Entregado) continue;

            Vector2 pos = PosicionEnRuta(it);
            Raylib.DrawCircleV(pos, 12, it.Rechazado ? Color.Red : ColoresContenedor[it.Destino]);
            Raylib.DrawText($"{it.Datos.Id}", (int)pos.X - 5, (int)pos.Y - 32, 18, Color.DarkGray);
        }
    }
}

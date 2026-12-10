using System.Net.Http.Json;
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
    public string Prioridad = "";   // baja, media o alta (la decide la API)
    public float T;                 // avance: de 0 a 1 va por la banda, de 1 a 2 va por la curva
    public bool Entregado;
    public bool Rechazado;
}

internal static class Program
{
    private const int Ancho = 1200;
    private const int Alto = 760;

    // Direccion de la API (la que publique el primero). Si no responde, se usa el JSON local.
    private const string UrlApi = "http://localhost:5099/api/simular";

    // Peso (kg) que se dibuja con el tamano maximo.
    private const float PesoMaximo = 30f;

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

    // Caso de prueba que se esta mostrando: "" = lote normal, "_lleno", "_invalido" (son archivos en datos/).
    private static string caso = "";
    private static string nombreCaso = "Lote clasificable";

    // Estado de la API: Inicio, Cargando, Visualizacion, Error o Respaldo.
    private static readonly HttpClient cliente = new() { Timeout = TimeSpan.FromSeconds(3) };
    private static string estadoApi = "Inicio";
    private static string mensajeApi = "usando el JSON local (S: pedir a la API)";
    private static Respuesta? respuestaApi;   // la respuesta que llego; la toma el ciclo principal
    private static bool usarRespaldo;         // la tarea avisa que hay que volver al JSON local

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
            if (Raylib.IsKeyPressed(KeyboardKey.One)) CargarCaso("", "Lote clasificable");
            if (Raylib.IsKeyPressed(KeyboardKey.Two)) CargarCaso("_lleno", "Contenedor lleno");
            if (Raylib.IsKeyPressed(KeyboardKey.Three)) CargarCaso("_invalido", "Datos invalidos");
            if (Raylib.IsKeyPressed(KeyboardKey.J)) CargarCaso(caso, nombreCaso);
            if (Raylib.IsKeyPressed(KeyboardKey.S) && estadoApi != "Cargando") _ = PedirApi();
            RecibirDeLaApi();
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

        escenario = Leer<Peticion>($"escenario{caso}.json") ?? new Peticion();
        respuesta = Leer<Respuesta>($"respuesta{caso}.json") ?? new Respuesta();
        PrepararDatos();
    }

    // Cambia de caso de prueba (o recarga el actual) y vuelve al estado Inicio.
    private static void CargarCaso(string sufijo, string nombre)
    {
        caso = sufijo;
        nombreCaso = nombre;
        CargarDatos();
        estadoApi = "Inicio";
        mensajeApi = "usando el JSON local (S: pedir a la API)";
    }

    // Deja los datos listos para usarse, vengan de los archivos o de la API.
    private static void PrepararDatos()
    {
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

        float v = respuesta.Visual.Velocidad;
        if (v <= 0 || v > 5) Avisar($"La velocidad ({v}) debe estar entre 0 y 5");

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
    // Piezas para dibujar tarjetas y tablas (solo rectangulos y texto)
    // ---------------------------------------------------------------

    // Una tarjeta: fondo blanco, borde gris y una barra de color arriba con el titulo.
    private static void Panel(int x, int y, int ancho, int alto, string titulo, Color barra)
    {
        Raylib.DrawRectangle(x, y, ancho, alto, Color.White);
        Raylib.DrawRectangle(x, y, ancho, 26, barra);
        Raylib.DrawText(titulo, x + 10, y + 5, 18, Color.White);
        Raylib.DrawRectangleLines(x, y, ancho, alto, Color.Gray);
    }

    // La barra azul de arriba: titulo del programa y las teclas.
    private static void Encabezado(string teclas)
    {
        Raylib.DrawRectangle(0, 0, Ancho, 112, Color.DarkBlue);
        Raylib.DrawText("Separacion y recuperacion de residuos", 30, 12, 30, Color.White);
        Raylib.DrawText(teclas, 30, 52, 18, Color.LightGray);
    }

    // Ancho de cada columna de la tabla de datos: ID, material, peso, contaminacion, reutilizable, destino, prioridad, estado.
    private static readonly int[] AnchosTabla = { 60, 200, 120, 150, 160, 170, 150, 150 };

    // Escribe un texto dentro de una columna de la tabla (col empieza en 0).
    private static void Celda(string? texto, int col, int y, Color color)
    {
        int x = 20;
        for (int i = 0; i < col; i++) x += AnchosTabla[i];
        Raylib.DrawText(texto ?? "", x + 10, y + 5, 18, color);
    }

    // ---------------------------------------------------------------
    // Mostrar los datos leidos en una tabla (tecla D)
    // ---------------------------------------------------------------

    private static void DibujarDatos()
    {
        Encabezado("Datos leidos de los JSON    D: volver al dibujo    J: recargar    ESC: salir");

        // Escenario y capacidades
        Capacidades cap = escenario.Variables.Capacidades;
        Panel(20, 124, 1160, 62, "ESCENARIO", Color.DarkBlue);
        Raylib.DrawText(
            $"{escenario.Nombre}    |    Capacidades (kg):  reciclaje {cap.Reciclaje}   organico {cap.Organico}   especial {cap.Especial}",
            34, 156, 18, Color.DarkGray);

        // Fila de titulos de la tabla
        string[] titulos = { "ID", "Material", "Peso (kg)", "Contaminacion", "Reutilizable", "Destino", "Prioridad", "Estado" };
        Raylib.DrawRectangle(20, 198, 1160, 30, Color.DarkBlue);
        for (int i = 0; i < titulos.Length; i++) Celda(titulos[i], i, 199, Color.White);

        // Una fila por residuo (maximo 10). Un valor malo se escribe en rojo.
        List<Residuo> lista = escenario.Variables.Residuos;
        int y = 228;
        for (int f = 0; f < lista.Count && f < 10; f++)
        {
            Residuo r = lista[f];
            Clasificado? c = BuscarClasificado(r.Id);
            bool destinoBien = c != null && Nombres.Contains(c.Destino);

            Raylib.DrawRectangle(20, y, 1160, 28, Color.White);
            Raylib.DrawLine(20, y + 28, 1180, y + 28, Color.LightGray);

            Celda($"{r.Id}", 0, y, Color.DarkGray);
            Celda(r.Material, 1, y, Color.DarkGray);
            Celda($"{r.Peso:F1}", 2, y, r.Peso > 0 ? Color.DarkGray : Color.Red);
            Celda($"{r.Contaminacion}", 3, y, (r.Contaminacion >= 0 && r.Contaminacion <= 5) ? Color.DarkGray : Color.Red);
            Celda(r.Reutilizable ? "si" : "no", 4, y, Color.DarkGray);
            Celda(c == null ? "sin clasificar" : c.Destino, 5, y, destinoBien ? Color.DarkGray : Color.Red);
            Celda(c == null ? "-" : c.Prioridad, 6, y, c == null ? Color.Gray : ColorDePrioridad(c.Prioridad));

            // El programa tambien rechaza un peso de 0 o menos, aunque el JSON diga "aceptado".
            string estado = c == null ? "-" : (r.Peso <= 0 ? "rechazado" : c.Estado);
            Celda(estado, 7, y, c == null ? Color.Gray : (estado == "aceptado" ? Color.DarkGreen : Color.Red));
            y += 28;
        }

        // Lineas entre columnas y borde de toda la tabla
        int xLinea = 20;
        for (int i = 0; i < AnchosTabla.Length - 1; i++)
        {
            xLinea += AnchosTabla[i];
            Raylib.DrawLine(xLinea, 228, xLinea, y, Color.LightGray);
        }
        Raylib.DrawRectangleLines(20, 198, 1160, y - 198, Color.Gray);

        if (lista.Count > 10)
        {
            Raylib.DrawText($"... y {lista.Count - 10} residuos mas", 30, y + 4, 18, Color.Gray);
            y += 26;
        }

        // Lo que contesto la API
        Panel(20, y + 14, 1160, 62, "RESPUESTA DE LA API", Color.DarkBlue);
        Raylib.DrawText(
            $"Recuperacion: {respuesta.Resultado.Recuperacion:F1} kg    |    Visual:  velocidad {respuesta.Visual.Velocidad}   cantidad {respuesta.Visual.Cantidad}   color {respuesta.Visual.NombreColor}",
            34, y + 14 + 32, 18, Color.DarkGray);

        // Avisos: verde si todo esta bien; si no, rojo y uno por linea (los que quepan)
        int ay = y + 14 + 62 + 12;
        if (avisos.Count == 0)
        {
            Panel(20, ay, 1160, 62, "AVISOS", Color.DarkGreen);
            Raylib.DrawText("Datos validos: no hay avisos", 34, ay + 36, 18, Color.DarkGreen);
            return;
        }

        int maxLineas = Math.Max(1, (Alto - 12 - ay - 40) / 22);
        int mostrar = avisos.Count > maxLineas ? maxLineas - 1 : avisos.Count;
        int lineas = mostrar + (mostrar < avisos.Count ? 1 : 0);

        Panel(20, ay, 1160, 40 + 22 * lineas, $"AVISOS ({avisos.Count})", Color.Red);
        for (int i = 0; i < mostrar; i++)
            Raylib.DrawText("- " + avisos[i], 34, ay + 34 + 22 * i, 18, Color.Red);
        if (mostrar < avisos.Count)
            Raylib.DrawText($"... y {avisos.Count - mostrar} avisos mas", 34, ay + 34 + 22 * mostrar, 18, Color.Red);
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
        Encabezado("S: API    1 2 3: casos    P: pausa    R: repetir    D: datos    J: recargar");
        if (pausa) Raylib.DrawText("PAUSA", 1060, 20, 28, Color.Orange);

        // Barra con el estado de la API (y los avisos, si los hay)
        Raylib.DrawRectangle(20, 78, 1160, 26, Color.White);
        Raylib.DrawText($"Fuente de datos: {estadoApi} - {mensajeApi}", 30, 82, 18, ColorDeEstado());
        if (avisos.Count > 0)
            Raylib.DrawText($"Avisos: {avisos.Count} (D para verlos)", 930, 82, 18, Color.Red);

        // Zona de la banda y los contenedores; cada contenedor tiene su tarjeta
        Raylib.DrawRectangle(20, 120, 1160, 480, Color.White);
        Raylib.DrawRectangleLines(20, 120, 1160, 480, Color.Gray);
        for (int i = 0; i < 3; i++)
        {
            int x = 560 + 220 * i - 12;
            Raylib.DrawRectangle(x, 322, 174, 272, Color.RayWhite);
            Raylib.DrawRectangle(x, 322, 174, 6, ColoresContenedor[i]);
            Raylib.DrawRectangleLines(x, 322, 174, 272, Color.Gray);
        }

        DibujarBanda();
        DibujarRutas();
        DibujarResumen();
        for (int i = 0; i < 3; i++) DibujarContenedor(i, 560 + 220 * i);
        DibujarResiduos();

        // Leyenda
        Panel(20, 608, 1160, 138, "COMO LEER LA PANTALLA", Color.DarkBlue);
        Raylib.DrawText("Contenedores: azul = reciclaje | cafe = organico | morado = especial", 34, 640, 18, Color.DarkGray);
        Raylib.DrawText("La barra de cada contenedor muestra cuanto se ha llenado (rojo = casi lleno).", 34, 661, 18, Color.DarkGray);
        Raylib.DrawText("Cada residuo es una flecha: mas grande = mas pesado, y apunta hacia donde va.", 34, 682, 18, Color.DarkGray);
        Raylib.DrawText("El circulo alrededor de la flecha es la alerta: mas grande = mas contaminacion.", 34, 703, 18, Color.DarkGray);
        Raylib.DrawText("Color del circulo = prioridad: verde baja, naranja media, rojo alta.", 34, 724, 18, Color.DarkGray);
    }

    // La banda: un rectangulo gris con rodillos. Los residuos entran por la izquierda.
    private static void DibujarBanda()
    {
        Raylib.DrawText("ENTRADA", 40, 126, 18, Color.Gray);
        Raylib.DrawText("BANDA DE SEPARACION", 170, 126, 18, Color.Gray);
        Raylib.DrawRectangle(40, 150, 480, 40, Color.DarkGray);
        for (int x = 60; x <= 500; x += 40) Raylib.DrawCircle(x, 170, 6, Color.Gray);
    }

    // Datos que manda la API para el lote completo, dentro de una tarjeta.
    private static void DibujarResumen()
    {
        Panel(40, 236, 400, 348, "RESUMEN DEL LOTE", Color.DarkBlue);

        Raylib.DrawText($"Caso: {nombreCaso}", 54, 272, 20, Color.DarkBlue);
        Raylib.DrawLine(50, 302, 430, 302, Color.LightGray);

        Raylib.DrawText($"Residuos: {respuesta.Visual.Cantidad}", 54, 312, 20, Color.DarkGray);
        Raylib.DrawText($"Recuperacion: {respuesta.Resultado.Recuperacion:F1} kg", 54, 340, 20, Color.DarkGray);
        Raylib.DrawText($"Velocidad de la banda: {respuesta.Visual.Velocidad}", 54, 368, 20, Color.DarkGray);
        Raylib.DrawCircle(64, 408, 10, ColorDelSistema());
        Raylib.DrawText($"Estado del sistema: {respuesta.Visual.NombreColor}", 82, 398, 20, Color.DarkGray);
        Raylib.DrawLine(50, 432, 430, 432, Color.LightGray);

        int rechazados = items.Count(x => x.Rechazado);
        int entregados = items.Count(x => x.Entregado);
        int aceptados = items.Count - rechazados;
        Raylib.DrawText($"Entregados: {entregados} de {aceptados}", 54, 444, 20, Color.DarkGray);
        if (rechazados > 0) Raylib.DrawText($"Rechazados: {rechazados}", 54, 472, 20, Color.Red);
        if (aceptados > 0 && entregados == aceptados)
            Raylib.DrawText("Lote completo (R: repetir)", 54, 500, 20, Color.DarkGreen);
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
                Prioridad = c.Prioridad,
                Inicio = turno * 1.5f,
                Rechazado = c.Estado == "rechazado" || r.Peso <= 0   // peso invalido: tambien se rechaza
            });
            turno++;
        }
    }

    // Se llama en cada cuadro: avanza el reloj y mueve cada residuo segun la velocidad de la API.
    private static void Actualizar(float dt)
    {
        tiempo += dt;
        float avance = Math.Clamp(respuesta.Visual.Velocidad, 0f, 5f) * dt * 0.35f;   // nunca hacia atras ni demasiado rapido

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

    // Donde esta un residuo con avance t: en la banda (linea recta) o en la curva.
    private static Vector2 PosicionEnRuta(int destino, float t)
    {
        t = Math.Min(t, 2f);
        if (t < 1f) return Vector2.Lerp(EntradaBanda, FinBanda, t);

        Vector2[] p = RutaA(destino);
        return EvaluarBezier(p[0], p[1], p[2], p[3], t - 1f);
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

    // =====================================================================
    // BLOQUE 4: RESIDUOS CON MATRICES (traslacion, rotacion y escala)
    // =====================================================================

    // La forma de la flecha en coordenadas locales (centrada en 0,0 y apuntando a la derecha).
    private static readonly Vector2[] FormaResiduo = { new(1, 0), new(-1, -1), new(-1, 1) };

    private static float[,] Traslacion(float tx, float ty) => new float[,] { { 1, 0, tx }, { 0, 1, ty }, { 0, 0, 1 } };

    private static float[,] Escala(float sx, float sy) => new float[,] { { sx, 0, 0 }, { 0, sy, 0 }, { 0, 0, 1 } };

    private static float[,] Rotacion(float grados)
    {
        float theta = grados * MathF.PI / 180f;   // Sin y Cos trabajan con radianes
        float c = MathF.Cos(theta);
        float s = MathF.Sin(theta);
        return new float[,] { { c, -s, 0 }, { s, c, 0 }, { 0, 0, 1 } };
    }

    // Multiplicacion de matrices 3x3.
    private static float[,] Multiplicar(float[,] a, float[,] b)
    {
        float[,] r = new float[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++)
                    r[i, j] += a[i, k] * b[k, j];
        return r;
    }

    // Aplica la matriz a un punto: p nueva = M por p.
    private static Vector2 AplicarPunto(float[,] m, Vector2 p) => new(
        m[0, 0] * p.X + m[0, 1] * p.Y + m[0, 2],
        m[1, 0] * p.X + m[1, 1] * p.Y + m[1, 2]);

    // El peso decide el tamano: de 0.6 (muy ligero) a 1.4 (peso maximo).
    private static float EscalaPorPeso(float peso) => 0.6f + 0.8f * Math.Clamp(peso / PesoMaximo, 0f, 1f);

    // Angulo (en grados) hacia donde apunta un vector de movimiento.
    private static float DireccionEnGrados(Vector2 d) => MathF.Atan2(d.Y, d.X) * 180f / MathF.PI;

    // M = T * R * S: primero se escala, luego se gira y al final se traslada a la posicion.
    private static void DibujarFlecha(Vector2 pos, float angulo, float tam, Color color)
    {
        float[,] m = Multiplicar(Traslacion(pos.X, pos.Y), Multiplicar(Rotacion(angulo), Escala(tam, tam)));

        Vector2 a = AplicarPunto(m, FormaResiduo[0]);
        Vector2 b = AplicarPunto(m, FormaResiduo[1]);
        Vector2 c = AplicarPunto(m, FormaResiduo[2]);

        // Raylib solo pinta un triangulo en un sentido de giro; con las dos lineas siempre se ve.
        Raylib.DrawTriangle(a, b, c, color);
        Raylib.DrawTriangle(a, c, b, color);
        Raylib.DrawLineEx(a, b, 2f, Color.Black);
        Raylib.DrawLineEx(b, c, 2f, Color.Black);
        Raylib.DrawLineEx(c, a, 2f, Color.Black);
    }

    // Cada residuo: posicion (T), direccion (R) y tamano segun el peso (S).
    private static void DibujarResiduos()
    {
        foreach (Item it in items)
        {
            if (tiempo < it.Inicio || it.Entregado) continue;

            Vector2 pos = PosicionEnRuta(it.Destino, it.T);
            Vector2 adelante = PosicionEnRuta(it.Destino, it.T + 0.02f);
            float angulo = it.Rechazado ? 0f : DireccionEnGrados(adelante - pos);
            float tam = 14f * EscalaPorPeso(it.Datos.Peso);
            Color color = it.Rechazado ? Color.Red : ColoresContenedor[it.Destino];

            DibujarAlerta(pos, it);
            DibujarFlecha(pos, angulo, tam, color);
            Raylib.DrawText($"{it.Datos.Id} {it.Datos.Material}", (int)pos.X - 20, (int)pos.Y + 26, 18, Color.DarkGray);
        }
    }

    // =====================================================================
    // BLOQUE 5: ALERTA (circulo con Bresenham, solo con DrawPixel)
    // =====================================================================

    // El color del circulo depende de la prioridad que decidio la API.
    private static Color ColorDePrioridad(string prioridad) => prioridad switch
    {
        "baja" => Color.DarkGreen,
        "media" => Color.Orange,
        "alta" => Color.Red,
        _ => Color.Gray
    };

    // Ocho puntos simetricos: se calcula un octante y se refleja con cambios de signo e intercambio de x y y.
    private static void DibujarOchoPuntos(int xc, int yc, int x, int y, Color color)
    {
        Raylib.DrawPixel(xc + x, yc + y, color);
        Raylib.DrawPixel(xc - x, yc + y, color);
        Raylib.DrawPixel(xc + x, yc - y, color);
        Raylib.DrawPixel(xc - x, yc - y, color);
        Raylib.DrawPixel(xc + y, yc + x, color);
        Raylib.DrawPixel(xc - y, yc + x, color);
        Raylib.DrawPixel(xc + y, yc - x, color);
        Raylib.DrawPixel(xc - y, yc - x, color);
    }

    // Bresenham para circulos: e empieza en 3 - 2r y decide cuando y baja.
    private static void DibujarCirculoBresenham(int xc, int yc, int radio, Color color)
    {
        int x = 0;
        int y = radio;
        int e = 3 - 2 * radio;

        while (x <= y)
        {
            DibujarOchoPuntos(xc, yc, x, y, color);

            if (e < 0)
            {
                e += 4 * x + 6;
            }
            else
            {
                e += 4 * (x - y) + 10;
                y--;
            }

            x++;
        }
    }

    // Circulo de alerta: el radio crece con la contaminacion (0 a 5) y el color depende de la prioridad.
    private static void DibujarAlerta(Vector2 pos, Item it)
    {
        int radio = 24 + 6 * Math.Clamp(it.Datos.Contaminacion, 0, 5);
        Color color = ColorDePrioridad(it.Prioridad);
        int xc = (int)MathF.Round(pos.X);
        int yc = (int)MathF.Round(pos.Y);

        DibujarCirculoBresenham(xc, yc, radio, color);
        DibujarCirculoBresenham(xc, yc, radio + 1, color);   // dos circulos pegados para que se vea mas grueso
    }

    // =====================================================================
    // BLOQUE 6: API CON RESPALDO
    // La peticion NO se hace en cada cuadro: solo cuando se presiona S.
    // =====================================================================

    // Color del texto segun el estado de la API.
    private static Color ColorDeEstado() => estadoApi switch
    {
        "Visualizacion" => Color.DarkGreen,
        "Cargando" => Color.Orange,
        "Respaldo" => Color.Orange,
        "Error" => Color.Red,
        _ => Color.Gray
    };

    // Manda el escenario por POST y espera la respuesta sin congelar la ventana (await).
    // Esta tarea corre aparte: solo deja avisos en las variables; el ciclo principal los aplica.
    private static async Task PedirApi()
    {
        estadoApi = "Cargando";
        mensajeApi = "pidiendo POST /api/simular";

        try
        {
            HttpResponseMessage r = await cliente.PostAsJsonAsync(UrlApi, escenario);

            // La API contesto con un error (por ejemplo 400): se muestra y se conservan los datos actuales.
            if (!r.IsSuccessStatusCode)
            {
                estadoApi = "Error";
                mensajeApi = $"la API respondio {(int)r.StatusCode}; se conservan los datos actuales";
                return;
            }

            Respuesta? nueva = await r.Content.ReadFromJsonAsync<Respuesta>();
            if (nueva == null) throw new JsonException("respuesta vacia");

            respuestaApi = nueva;
            estadoApi = "Visualizacion";
            mensajeApi = "datos recibidos de la API";
        }
        catch (Exception ex)
        {
            // Sin conexion, tiempo agotado o JSON invalido: se vuelve al JSON local.
            string motivo = (ex is HttpRequestException) ? "sin conexion"
                          : (ex is TaskCanceledException) ? "tiempo agotado"
                          : (ex is JsonException) ? "respuesta invalida"
                          : "error inesperado";

            usarRespaldo = true;
            estadoApi = "Respaldo";
            mensajeApi = $"{motivo}; se usa el JSON local";
        }
    }

    // Se llama en cada cuadro, pero solo actua si la tarea dejo algo nuevo.
    private static void RecibirDeLaApi()
    {
        Respuesta? nueva = respuestaApi;
        if (nueva != null)
        {
            respuestaApi = null;
            avisos.Clear();
            respuesta = nueva;
            PrepararDatos();
        }

        if (usarRespaldo)
        {
            usarRespaldo = false;
            CargarDatos();
        }
    }
}

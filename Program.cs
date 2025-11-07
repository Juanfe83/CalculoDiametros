using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

class Trozo
{
    public int Label { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Radius_Pixels { get; set; }
    public double DiametroCm { get; set; }
    public int DiametroParMenor { get; set; }
}

class Resultado
{
    public List<Trozo> Trozos { get; set; } = new List<Trozo>();
    public double PromedioDiametroCm { get; set; }
    public double PromedioDiametroParMenor { get; set; }
    public double CmPorPixel { get; set; }
}

class AlturaInfo
{
    public float X { get; set; }
    public float Altura_Pixeles { get; set; }
    public double Altura_Cm { get; set; }
    public float[] PuntoBase { get; set; } = new float[2];
    public float[] PuntoTope { get; set; } = new float[2];
}

class ResultadoAlturas
{
    public Dictionary<string, float> LineaBase { get; set; } = new Dictionary<string, float>();
    public float[] Base_P1 { get; set; } = new float[2];
    public float[] Base_P2 { get; set; } = new float[2];
    public List<AlturaInfo> Alturas { get; set; } = new List<AlturaInfo>();
    public List<AlturaInfo> AlturasValidas { get; set; } = new List<AlturaInfo>();
    public double AlturaCentral_Cm { get; set; }
    public double PromedioAlturas_Cm { get; set; }
    public double PromedioAlturasFiltrado_Cm { get; set; }
    public List<float[]> PuntosSeleccionados { get; set; } = new List<float[]>();
    public double CmPorPixel { get; set; }
}

class Configuracion
{
    public string InputJsonPath { get; set; } = "Datos_input.json";
    public string InputImagePath { get; set; } = "Foto_input.jpg";

    public string OutputJsonPath { get; set; } = "resultado_trozos.json";
    public string OutputImagePath { get; set; } = "imagen_resultado.jpg";

    public string OutputAlturasJsonPath { get; set; } = "resultados_alturas.json";
    public string OutputAlturasImagePath { get; set; } = "imagen_resultado_alturas.jpg";

    public double AnchoFisicoCm { get; set; } = 240.0;

    public Color ColorCirculo { get; set; } = Color.Red;
    public float GrosorCirculo { get; set; } = 3f;
    public Color ColorTexto { get; set; } = Color.Yellow;
    public string FuenteTexto { get; set; } = "Arial";
    public float TamañoFuente { get; set; } = 16f;

    public Color ColorBase { get; set; } = Color.Red;
    public float GrosorBase { get; set; } = 5f;
    public Color ColorAlturas { get; set; } = Color.Yellow;
    public float GrosorAlturas { get; set; } = 4f;

    public Color ColorPuntosSeleccionados { get; set; } = Color.Orange;
    public float RadioPuntoSeleccionado { get; set; } = 4f;

    public double FactorBandaInferior { get; set; } = 0.8;
    public double PercentilFallback { get; set; } = 0.2;
}

class Program
{
    static bool EsLabelValido(dynamic t)
    {
        try
        {
            string sLabel = Convert.ToString(t?.Label) ?? string.Empty;
            return !string.IsNullOrWhiteSpace(sLabel) && int.TryParse(sLabel, out _);
        }
        catch { return false; }
    }

    static void DibujarLinea(IImageProcessingContext ctx, Color color, float grosor, PointF p0, PointF p1)
    {
        var pb = new PathBuilder();
        pb.AddLine(p0, p1);
        ctx.Draw(color, grosor, pb.Build());
    }

    static (double a, double b) RegresionLineal(IEnumerable<(double x, double y)> pts)
    {
        int n = 0; double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
        foreach (var p in pts) { n++; sumX += p.x; sumY += p.y; sumXY += p.x * p.y; sumX2 += p.x * p.x; }
        if (n < 2) return (0, 0);
        double denom = (n * sumX2 - sumX * sumX); if (Math.Abs(denom) < 1e-6) denom = 1e-6;
        double a = (n * sumXY - sumX * sumY) / denom;
        double b = (sumY - a * sumX) / n;
        return (a, b);
    }

    static double Mediana(IEnumerable<int> values)
    {
        var arr = values.OrderBy(v => v).ToArray();
        if (arr.Length == 0) return 0;
        int mid = arr.Length / 2;
        return (arr.Length % 2 == 1) ? arr[mid] : 0.5 * (arr[mid - 1] + arr[mid]);
    }

    static void Main(string[] args)
    {
        var config = new Configuracion();

        if (!File.Exists(config.InputJsonPath) || !File.Exists(config.InputImagePath))
        {
            Console.Error.WriteLine("Faltan archivos de entrada.");
            return;
        }

        // --- Cargar y filtrar detecciones ---
        var rawJson = File.ReadAllText(config.InputJsonPath);
        var trozosOriginal = JsonConvert.DeserializeObject<List<dynamic>>(rawJson) ?? new List<dynamic>();
        var trozosValidosDyn = trozosOriginal.Where(EsLabelValido).ToList();

        var trozosValidos = new List<Trozo>();
        foreach (var t in trozosValidosDyn)
        {
            if (!int.TryParse(Convert.ToString(t.X) ?? "", out int x)) continue;
            if (!int.TryParse(Convert.ToString(t.Y) ?? "", out int y)) y = 0;
            if (!int.TryParse(Convert.ToString(t.Radius_Pixels) ?? "", out int r)) continue;
            if (!int.TryParse(Convert.ToString(t.Label) ?? "", out int label)) continue;
            if (r <= 0) continue;
            trozosValidos.Add(new Trozo { Label = label, X = x, Y = y, Radius_Pixels = r });
        }
        if (trozosValidos.Count == 0)
        {
            Console.Error.WriteLine("Sin detecciones válidas con label numérico.");
            return;
        }

        // --- Escala cm/pixel ---
        int minX = int.MaxValue, maxX = int.MinValue;
        foreach (var t in trozosValidos) { minX = Math.Min(minX, t.X - t.Radius_Pixels); maxX = Math.Max(maxX, t.X + t.Radius_Pixels); }
        double anchoPixeles = maxX - minX;
        if (anchoPixeles <= 0) { Console.Error.WriteLine("No se pudo estimar el ancho en píxeles."); return; }
        double cmPorPixel = config.AnchoFisicoCm / anchoPixeles;

        // --- Calcular diámetros y JSON 1 ---
        var resultado = new Resultado { CmPorPixel = cmPorPixel };
        foreach (var t in trozosValidos)
        {
            double diametroCm = 2 * t.Radius_Pixels * cmPorPixel;
            int parMenor = ((int)(diametroCm / 2)) * 2;
            resultado.Trozos.Add(new Trozo
            {
                Label = t.Label,
                X = t.X, Y = t.Y, Radius_Pixels = t.Radius_Pixels,
                DiametroCm = Math.Round(diametroCm, 2),
                DiametroParMenor = parMenor
            });
        }
        resultado.PromedioDiametroCm = Math.Round(resultado.Trozos.Average(z => z.DiametroCm), 2);
        resultado.PromedioDiametroParMenor = Math.Round(resultado.Trozos.Average(z => z.DiametroParMenor), 2);
        File.WriteAllText(config.OutputJsonPath, JsonConvert.SerializeObject(resultado, Formatting.Indented));

        // --- Imagen de diámetros ---
        Font font1;
        try { font1 = SystemFonts.CreateFont(config.FuenteTexto, config.TamañoFuente, FontStyle.Bold); }
        catch { font1 = SystemFonts.Collection.Families.First().CreateFont(config.TamañoFuente, FontStyle.Bold); }

        using (Image<Rgba32> image = Image.Load<Rgba32>(config.InputImagePath))
        {
            image.Mutate(ctx =>
            {
                foreach (var t in resultado.Trozos)
                {
                    int diametroPix = t.Radius_Pixels * 2;
                    var circle = new EllipsePolygon(new PointF(t.X, t.Y), diametroPix / 2f);
                    ctx.Draw(config.ColorCirculo, config.GrosorCirculo, circle);

                    string text = $"{t.DiametroParMenor} cm";
                    float approxW = text.Length * font1.Size * 0.6f;
                    var pos = new PointF(t.X - approxW / 2f, t.Y - font1.Size / 2f);
                    ctx.DrawText(text, font1, config.ColorTexto, pos);
                }
            });
            image.Save(config.OutputImagePath);
        }

        // --- ALTURAS: base con SOLO la fila inferior (banda dinámica) ---
        var bottoms = resultado.Trozos.Select(tr => new { X = (double)tr.X, Yb = (double)(tr.Y + tr.Radius_Pixels), R = tr.Radius_Pixels }).ToList();
        double ybMax = bottoms.Max(p => p.Yb);
        double medR = Mediana(bottoms.Select(p => (int)p.R));
        double band = Math.Max(8.0, config.FactorBandaInferior * medR);
        var seleccionados = bottoms.Where(p => p.Yb >= ybMax - band).ToList();
        if (seleccionados.Count < 2)
        {
            int takeK = Math.Max(2, (int)Math.Round(bottoms.Count * config.PercentilFallback));
            seleccionados = bottoms.OrderByDescending(p => p.Yb).Take(takeK).ToList();
        }

        var (a, b) = RegresionLineal(seleccionados.Select(p => (p.X, p.Yb)));
        float xA = minX, xB = maxX;
        float yA = (float)(a * xA + b), yB = (float)(a * xB + b);

        // normal hacia "arriba"
        float nx = (float)a, ny = -1f;
        float nlen = (float)Math.Sqrt(nx * nx + ny * ny);
        if (nlen < 1e-6f) { nx = 0f; ny = -1f; nlen = 1f; }
        nx /= nlen; ny /= nlen;

        // 9 posiciones a lo largo de la base
        var xs = Enumerable.Range(0, 9).Select(i => xA + (i / 8f) * (xB - xA)).ToList();

        float RayCircleLast(PointF p0, float dx, float dy, PointF c, float r)
        {
            float fx = p0.X - c.X, fy = p0.Y - c.Y;
            float B = 2f * (fx * dx + fy * dy);
            float C = fx * fx + fy * fy - r * r;
            float disc = B * B - 4f * C;
            if (disc < 0f) return float.NegativeInfinity;
            float sqrt = (float)Math.Sqrt(disc);
            float t1 = (-B - sqrt) / 2f, t2 = (-B + sqrt) / 2f;
            float tmax = float.NegativeInfinity;
            if (t1 >= 0f) tmax = t1;
            if (t2 >= 0f && t2 > tmax) tmax = t2;
            return tmax;
        }

        float YOnBase(float x) => (float)(a * x + b);

        var alturas = new List<AlturaInfo>();
        foreach (var x in xs)
        {
            var p0 = new PointF(x, YOnBase(x));
            float bestT = float.NegativeInfinity;
            foreach (var tr in resultado.Trozos)
            {
                var c = new PointF(tr.X, tr.Y);
                float tHit = RayCircleLast(p0, nx, ny, c, tr.Radius_Pixels);
                if (tHit > bestT) bestT = tHit;
            }
            if (bestT < 1f || float.IsInfinity(bestT) || float.IsNaN(bestT)) continue;
            float alturaPix = bestT;
            var p1 = new PointF(p0.X + nx * alturaPix, p0.Y + ny * alturaPix);
            alturas.Add(new AlturaInfo { X = x, Altura_Pixeles = alturaPix, Altura_Cm = Math.Round(alturaPix * cmPorPixel, 2), PuntoBase = new float[] { p0.X, p0.Y }, PuntoTope = new float[] { p1.X, p1.Y } });
        }

        // --- Filtrado de outliers: ±50% del promedio ---
        double promedio = (alturas.Count > 0) ? alturas.Average(h => h.Altura_Cm) : 0.0;
        double limInf = promedio * 0.5;
        double limSup = promedio * 1.5;
        var alturasValidas = alturas.Where(h => h.Altura_Cm >= limInf && h.Altura_Cm <= limSup).ToList();
        double promedioFiltrado = (alturasValidas.Count > 0) ? Math.Round(alturasValidas.Average(h => h.Altura_Cm), 2) : 0.0;
        double alturaCentral = (alturasValidas.Count > 0) ? alturasValidas.OrderBy(h => Math.Abs(h.X - (xA + xB) / 2)).First().Altura_Cm : 0.0;

        var resAlt = new ResultadoAlturas
        {
            LineaBase = new Dictionary<string, float> { { "pendiente_a", (float)a }, { "intercepto_b", (float)b } },
            Base_P1 = new float[] { xA, yA }, Base_P2 = new float[] { xB, yB },
            Alturas = alturas, AlturasValidas = alturasValidas,
            AlturaCentral_Cm = Math.Round(alturaCentral, 2),
            PromedioAlturas_Cm = Math.Round(promedio, 2),
            PromedioAlturasFiltrado_Cm = promedioFiltrado,
            PuntosSeleccionados = seleccionados.Select(p => new float[] { (float)p.X, (float)p.Yb }).ToList(),
            CmPorPixel = cmPorPixel
        };
        File.WriteAllText(config.OutputAlturasJsonPath, JsonConvert.SerializeObject(resAlt, Formatting.Indented));

        // --- Imagen de alturas (solo válidas) + puntos seleccionados ---
        Font font2;
        try { font2 = SystemFonts.CreateFont(config.FuenteTexto, config.TamañoFuente, FontStyle.Bold); }
        catch { font2 = SystemFonts.Collection.Families.First().CreateFont(config.TamañoFuente, FontStyle.Bold); }

        using (Image<Rgba32> imageAlt = Image.Load<Rgba32>(config.InputImagePath))
        {
            imageAlt.Mutate(ctx =>
            {
                DibujarLinea(ctx, config.ColorBase, config.GrosorBase, new PointF(xA, yA), new PointF(xB, yB));
                foreach (var h in alturasValidas)
                {
                    var p0 = new PointF(h.PuntoBase[0], h.PuntoBase[1]);
                    var p1 = new PointF(h.PuntoTope[0], h.PuntoTope[1]);
                    DibujarLinea(ctx, config.ColorAlturas, config.GrosorAlturas, p0, p1);
                    string text = $"{h.Altura_Cm} cm";
                    float approxW = text.Length * font2.Size * 0.6f;
                    var pos = new PointF(p1.X - approxW / 2f, p1.Y - font2.Size - 2f);
                    ctx.DrawText(text, font2, config.ColorAlturas, pos);
                }
                foreach (var p in seleccionados)
                {
                    var dot = new EllipsePolygon(new PointF((float)p.X, (float)p.Yb), config.RadioPuntoSeleccionado);
                    ctx.Fill(config.ColorPuntosSeleccionados, dot);
                }
            });
            imageAlt.Save(config.OutputAlturasImagePath);
        }
    }
}
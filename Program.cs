using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using System.Linq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Drawing;
using SixLabors.Fonts;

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
}

class Configuracion
{
    public string InputJsonPath { get; set; } = "27355-B1_i0247.json";
    public string InputImagePath { get; set; } = "27355-B1.jpg";
    public string OutputJsonPath { get; set; } = "resultado_trozos.json";
    public string OutputImagePath { get; set; } = "imagen_resultado.jpg";
    public double AnchoFisicoCm { get; set; } = 240.0;

    // Parámetros visuales
    public Color ColorCirculo { get; set; } = Color.Red;
    public float GrosorCirculo { get; set; } = 3f;
    public Color ColorTexto { get; set; } = Color.Yellow;
    public string FuenteTexto { get; set; } = "Arial";
    public float TamañoFuente { get; set; } = 16f;
}

class Program
{
    static void Main(string[] args)
    {
        var config = new Configuracion();

        // Leer JSON original
    var trozosOriginal = JsonConvert.DeserializeObject<List<dynamic>>(File.ReadAllText(config.InputJsonPath)) ?? new List<dynamic>();

        // Calcular ancho total en píxeles
        int minX = int.MaxValue, maxX = int.MinValue;
        foreach (var t in trozosOriginal)
        {
            int x = (int)t.X;
            int r = (int)t.Radius_Pixels;
            minX = Math.Min(minX, x - r);
            maxX = Math.Max(maxX, x + r);
        }
        double anchoPixeles = maxX - minX;
        double cmPorPixel = config.AnchoFisicoCm / anchoPixeles;

        // Procesar trozos
        var resultado = new Resultado();
        foreach (var t in trozosOriginal)
        {
            int label = (int)t.Label;
            int x = (int)t.X;
            int y = (int)t.Y;
            int r = (int)t.Radius_Pixels;

            double diametroCm = 2 * r * cmPorPixel;
            int parMenor = ((int)(diametroCm / 2)) * 2;

            resultado.Trozos.Add(new Trozo
            {
                Label = label,
                X = x,
                Y = y,
                Radius_Pixels = r,
                DiametroCm = Math.Round(diametroCm, 2),
                DiametroParMenor = parMenor
            });
        }

        // Calcular promedios
        resultado.PromedioDiametroCm = Math.Round(resultado.Trozos.Average(t => t.DiametroCm), 2);
        resultado.PromedioDiametroParMenor = Math.Round(resultado.Trozos.Average(t => t.DiametroParMenor), 2);

        // Guardar JSON
        File.WriteAllText(config.OutputJsonPath, JsonConvert.SerializeObject(resultado, Formatting.Indented));

        // Dibujar en imagen usando ImageSharp
        // Crear fuente: intentar con la fuente del sistema especificada, si falla usar la primera disponible
        Font font;
        try
        {
            font = SystemFonts.CreateFont(config.FuenteTexto, config.TamañoFuente, FontStyle.Bold);
        }
        catch
        {
            var fallbackFamily = SystemFonts.Collection.Families.First();
            font = fallbackFamily.CreateFont(config.TamañoFuente, FontStyle.Bold);
        }

        using (Image<Rgba32> image = Image.Load<Rgba32>(config.InputImagePath))
        {
            image.Mutate(ctx =>
            {
                foreach (var t in resultado.Trozos)
                {
                    int diametroPixeles = t.Radius_Pixels * 2;
                    var center = new PointF(t.X, t.Y);

                    // Dibujar círculo (contorno)
                    var circle = new EllipsePolygon(center, diametroPixeles / 2f);
                    ctx.Draw(config.ColorCirculo, config.GrosorCirculo, circle);

                    // Dibujar texto centrado
                    var text = t.DiametroParMenor.ToString() + " cm";
                    // Estimación simple del tamaño del texto para centrarlo (evita dependencias de API de medida)
                    float approxWidth = text.Length * font.Size * 0.6f;
                    float approxHeight = font.Size;
                    var topLeft = new PointF(center.X - approxWidth / 2f, center.Y - approxHeight / 2f);
                    ctx.DrawText(text, font, config.ColorTexto, topLeft);
                }
            });

            image.Save(config.OutputImagePath);
        }

        Console.WriteLine("Proceso completado. Imagen y JSON generados.");
    }
}
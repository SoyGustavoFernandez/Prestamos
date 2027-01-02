using System.Text.RegularExpressions;
using Prestamos.Application.Abstractions;
using Prestamos.Domain.Plantillas;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Prestamos.Infrastructure.Pdf;

/// <summary>
/// Renderiza el Markdown restringido de RN-11: `#`..`###`, párrafos, **negrita**, *cursiva*, listas `-` y `1.`,
/// `---` y la tabla `{{Cronograma}}`. Respeta los saltos de línea y los renglones en blanco de más; `\*` es un asterisco
/// literal. `web/prestamos-web/src/app/shared/editor/formato.ts` debe interpretarlo igual.
/// No interpreta HTML, enlaces ni imágenes: todo es texto.
/// </summary>
internal sealed partial class GeneradorPdf : IGeneradorPdf
{
    static GeneradorPdf() => QuestPDF.Settings.License = LicenseType.Community;

    private abstract record Bloque;

    private sealed record Titulo(int Nivel, string Texto) : Bloque;

    private sealed record Parrafo(string Texto) : Bloque;

    private sealed record Elemento(string Marca, string Texto) : Bloque;

    private sealed record Linea : Bloque;

    private sealed record Renglon : Bloque;

    private sealed record TablaCronograma : Bloque;

    public byte[] GenerarContrato(string markdown, IReadOnlyDictionary<string, string> valores, IReadOnlyList<FilaCronograma> cronograma)
    {
        var bloques = Analizar(markdown);
        return Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(PageSizes.A4);
            pagina.Margin(2.2f, Unit.Centimetre);
            pagina.DefaultTextStyle(e => e.FontSize(10.5f).LineHeight(1.35f));
            pagina.Content().Column(columna =>
            {
                columna.Spacing(7);
                foreach (var bloque in bloques)
                {
                    switch (bloque)
                    {
                        case Titulo t:
                            columna.Item().PaddingTop(t.Nivel == 1 ? 0 : 6).Text(texto =>
                            {
                                var tamano = t.Nivel switch { 1 => 17f, 2 => 13f, _ => 11.5f };
                                Inline(texto, t.Texto, valores, estilo => estilo.FontSize(tamano).Bold());
                            });
                            break;
                        case Parrafo p:
                            columna.Item().Text(texto => Inline(texto, p.Texto, valores, null));
                            break;
                        case Elemento l:
                            columna.Item().PaddingLeft(12).Text(texto =>
                            {
                                texto.Span(l.Marca + " ");
                                Inline(texto, l.Texto, valores, null);
                            });
                            break;
                        case Linea:
                            columna.Item().LineHorizontal(0.7f).LineColor(Colors.Grey.Medium);
                            break;
                        case Renglon:
                            columna.Item().Height(14);
                            break;
                        case TablaCronograma:
                            columna.Item().Element(c => Tabla(c, cronograma));
                            break;
                    }
                }
            });
            pagina.Footer().AlignCenter().Text(t =>
            {
                t.DefaultTextStyle(e => e.FontSize(8.5f).FontColor(Colors.Grey.Darken1));
                t.Span("Página ");
                t.CurrentPageNumber();
                t.Span(" de ");
                t.TotalPages();
            });
        })).GeneratePdf();
    }

    private static void Tabla(IContainer contenedor, IReadOnlyList<FilaCronograma> filas) =>
        contenedor.Table(tabla =>
        {
            tabla.ColumnsDefinition(c =>
            {
                c.ConstantColumn(34);
                c.RelativeColumn(2);
                c.RelativeColumn(2);
                c.RelativeColumn(2);
                c.RelativeColumn(2);
            });
            tabla.Header(h =>
            {
                foreach (var titulo in new[] { "N.°", "Vencimiento", "Cuota (S/)", "Capital (S/)", "Interés (S/)" })
                {
                    h.Cell().Background(Colors.Grey.Lighten3).Border(0.5f).BorderColor(Colors.Grey.Medium)
                        .Padding(3).Text(titulo).Bold().FontSize(9.5f);
                }
            });
            foreach (var f in filas)
            {
                foreach (var celda in new[] { f.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture), f.Fecha, f.Monto, f.Capital, f.Interes })
                {
                    tabla.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).Text(celda).FontSize(9.5f);
                }
            }
        });

    private static void Inline(TextDescriptor texto, string fuente, IReadOnlyDictionary<string, string> valores, Func<TextSpanDescriptor, TextSpanDescriptor>? base_)
    {
        foreach (var tramo in TramosInline(fuente))
        {
            // Primero se separan los formatos y recién después se sustituyen los marcadores: un dato con `*` no cambia el estilo.
            var span = texto.Span(Marcadores.Reemplazar(tramo.Texto.Replace("\\*", "*", StringComparison.Ordinal), valores));
            if (base_ is not null)
            {
                span = base_(span);
            }

            if (tramo.Negrita)
            {
                span = span.Bold();
            }

            if (tramo.Cursiva)
            {
                span.Italic();
            }
        }
    }

    private sealed record Tramo(string Texto, bool Negrita, bool Cursiva);

    private static IEnumerable<Tramo> TramosInline(string texto)
    {
        var posicion = 0;
        foreach (Match m in FormatoInline().Matches(texto))
        {
            if (m.Index > posicion)
            {
                yield return new Tramo(texto[posicion..m.Index], false, false);
            }

            yield return m.Groups[1].Success
                ? new Tramo(m.Groups[1].Value, true, false)
                : new Tramo(m.Groups[2].Value, false, true);
            posicion = m.Index + m.Length;
        }

        if (posicion < texto.Length)
        {
            yield return new Tramo(texto[posicion..], false, false);
        }
    }

    private static List<Bloque> Analizar(string markdown)
    {
        var bloques = new List<Bloque>();
        var parrafo = new List<string>();
        var vacias = 0;

        void CerrarParrafo()
        {
            if (parrafo.Count > 0)
            {
                bloques.Add(new Parrafo(string.Join('\n', parrafo)));
                parrafo.Clear();
            }
        }

        foreach (var cruda in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var linea = cruda.Trim();
            if (linea.Length == 0)
            {
                CerrarParrafo();
                vacias++;
                continue;
            }

            // Una línea vacía separa bloques; cada dos más son un renglón en blanco.
            for (var i = 3; bloques.Count > 0 && i <= vacias; i += 2)
            {
                bloques.Add(new Renglon());
            }

            vacias = 0;
            if (linea == "{{Cronograma}}")
            {
                CerrarParrafo();
                bloques.Add(new TablaCronograma());
            }
            else if (linea == "---")
            {
                CerrarParrafo();
                bloques.Add(new Linea());
            }
            else if (Regex.Match(linea, @"^(#{1,3})\s+(.+)$") is { Success: true } h)
            {
                CerrarParrafo();
                bloques.Add(new Titulo(h.Groups[1].Length, h.Groups[2].Value));
            }
            else if (Regex.Match(linea, @"^(-|\d+\.)\s+(.+)$") is { Success: true } e)
            {
                CerrarParrafo();
                bloques.Add(new Elemento(e.Groups[1].Value == "-" ? "•" : e.Groups[1].Value, e.Groups[2].Value));
            }
            else
            {
                parrafo.Add(linea);
            }
        }

        CerrarParrafo();
        return bloques;
    }

    [GeneratedRegex(@"(?<!\\)\*\*(.+?)(?<!\\)\*\*|(?<!\\)\*(.+?)(?<!\\)\*", RegexOptions.Singleline)]
    private static partial Regex FormatoInline();
}

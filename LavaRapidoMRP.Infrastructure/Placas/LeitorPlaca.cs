using LavaRapidoMRP.Application.CheckIns;
using LavaRapidoMRP.Domain.Cadastros;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace LavaRapidoMRP.Infrastructure.Placas;

/// <summary>
/// Lê a placa de uma foto dentro do próprio servidor: a imagem não sai da loja e não é guardada.
/// Um modelo acha a placa na foto (YOLOv9) e outro lê os caracteres (CCT). Ambos rodam em CPU.
/// </summary>
public sealed class LeitorPlaca(ILogger<LeitorPlaca> log) : ILeitorPlaca, IDisposable
{
    private const int LadoDetector = 512;
    private const int LarguraOcr = 128, AlturaOcr = 64, Posicoes = 10;
    private const string Alfabeto = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_";
    private const float ConfiancaDetector = 0.3f, ConfiancaMinima = 0.5f, PenaDoAjuste = 0.8f;
    /// <summary>Placa menor que isto, em pixels, está longe demais para ler sem adivinhar.</summary>
    private const int LarguraMinima = 60;
    private const long MaximoPixels = 50_000_000;

    // Carregados no primeiro uso: quem só digita a placa não paga a memória.
    private readonly Lazy<InferenceSession> _detector = new(() => Abrir("yolo-v9-t-512-license-plates-end2end.onnx"));
    private readonly Lazy<InferenceSession> _ocr = new(() => Abrir("cct_s_v2_global.onnx"));

    public Task<LeituraPlaca?> LerAsync(byte[] foto, CancellationToken ct) => Task.Run(() => Ler(foto), ct);

    private LeituraPlaca? Ler(byte[] foto)
    {
        using var imagem = Decodificar(foto);
        if (imagem is null) return null;
        var recortes = Detectar(imagem);
        // Foto já recortada na placa: o detector pode não reconhecer, mas o leitor sim.
        if (recortes.Count == 0) recortes = [(SKRectI.Create(imagem.Width, imagem.Height), 0.5f)];

        // Vale a maior placa da foto: é a do carro que está chegando, e não a de quem está estacionado ao fundo.
        foreach (var (area, certeza) in recortes)
        {
            var (texto, confianca) = Reconhecer(imagem, area);
            log.LogDebug("Leitura com confiança {Confianca:P0}, detecção {Deteccao:P0}", confianca, certeza);
            if (confianca < ConfiancaMinima || Placa.Corrigir(texto) is not { } leitura) continue;
            return new LeituraPlaca(leitura.Placa, Math.Round((decimal)(leitura.Ajustada ? confianca * PenaDoAjuste : confianca) * 100, 1));
        }
        return null;
    }

    /// <summary>Aplica a rotação gravada pela câmera: sem isso, foto em pé chega deitada.</summary>
    private static SKBitmap? Decodificar(byte[] foto)
    {
        using var dados = SKData.CreateCopy(foto);
        using var codec = SKCodec.Create(dados);
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaximoPixels) return null;
        var original = SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        if (original is null) return null;
        var graus = codec.EncodedOrigin switch { SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.LeftBottom => 270, _ => 0 };
        if (graus == 0) return original;
        using (original)
        {
            var (l, a) = graus == 180 ? (original.Width, original.Height) : (original.Height, original.Width);
            var girada = new SKBitmap(new SKImageInfo(l, a, SKColorType.Rgba8888, SKAlphaType.Opaque));
            using var tela = new SKCanvas(girada);
            tela.Translate(l / 2f, a / 2f);
            tela.RotateDegrees(graus);
            using var fonte = SKImage.FromBitmap(original);
            tela.DrawImage(fonte, -original.Width / 2f, -original.Height / 2f, new SKSamplingOptions(SKFilterMode.Linear));
            return girada;
        }
    }

    private List<(SKRectI Area, float Certeza)> Detectar(SKBitmap imagem)
    {
        var escala = Math.Min((float)LadoDetector / imagem.Width, (float)LadoDetector / imagem.Height);
        var (l, a) = ((int)Math.Round(imagem.Width * escala), (int)Math.Round(imagem.Height * escala));
        var (dx, dy) = ((LadoDetector - l) / 2, (LadoDetector - a) / 2);
        using var quadro = Desenhar(imagem, SKRectI.Create(imagem.Width, imagem.Height), LadoDetector, LadoDetector, SKRect.Create(dx, dy, l, a));

        var pixels = quadro.GetPixelSpan();
        var entrada = new float[3 * LadoDetector * LadoDetector];
        const int plano = LadoDetector * LadoDetector;
        for (var i = 0; i < plano; i++)
            for (var c = 0; c < 3; c++)
                entrada[c * plano + i] = pixels[i * 4 + c] / 255f;

        var sessao = _detector.Value;
        using var saida = sessao.Run([NamedOnnxValue.CreateFromTensor(sessao.InputNames[0], new DenseTensor<float>(entrada, [1, 3, LadoDetector, LadoDetector]))]);
        var linhas = saida[0].AsTensor<float>();      // [lote, x1, y1, x2, y2, classe, certeza]
        var achados = new List<(SKRectI, float)>();
        for (var n = 0; n < linhas.Dimensions[0]; n++)
        {
            if (linhas[n, 6] < ConfiancaDetector) continue;
            var area = new SKRectI((int)((linhas[n, 1] - dx) / escala), (int)((linhas[n, 2] - dy) / escala), (int)((linhas[n, 3] - dx) / escala), (int)((linhas[n, 4] - dy) / escala));
            area.Intersect(SKRectI.Create(imagem.Width, imagem.Height));
            if (area.Width >= LarguraMinima) achados.Add((area, linhas[n, 6]));
        }
        return [.. achados.OrderByDescending(x => (long)x.Item1.Width * x.Item1.Height).Take(4)];
    }

    private (string Texto, float Confianca) Reconhecer(SKBitmap imagem, SKRectI area)
    {
        using var quadro = Desenhar(imagem, area, LarguraOcr, AlturaOcr, SKRect.Create(LarguraOcr, AlturaOcr));
        var pixels = quadro.GetPixelSpan();
        var entrada = new byte[LarguraOcr * AlturaOcr * 3];
        for (var i = 0; i < LarguraOcr * AlturaOcr; i++) pixels.Slice(i * 4, 3).CopyTo(entrada.AsSpan(i * 3));

        var sessao = _ocr.Value;
        using var saida = sessao.Run([NamedOnnxValue.CreateFromTensor(sessao.InputNames[0], new DenseTensor<byte>(entrada, [1, AlturaOcr, LarguraOcr, 3]))]);
        // O modelo também responde o país; a saída da placa é a que tem uma linha por posição.
        var valores = saida.Select(s => s.AsTensor<float>()).First(t => t.Length == Posicoes * Alfabeto.Length).ToArray();

        var texto = new List<char>(Posicoes);
        float soma = 0;
        for (var p = 0; p < Posicoes; p++)
        {
            var notas = valores.AsSpan(p * Alfabeto.Length, Alfabeto.Length);
            var maior = 0;
            for (var c = 1; c < notas.Length; c++) if (notas[c] > notas[maior]) maior = c;
            if (Alfabeto[maior] == '_') continue;
            texto.Add(Alfabeto[maior]);
            soma += notas[maior];
        }
        return (new string([.. texto]), texto.Count == 0 ? 0 : soma / texto.Count);
    }

    private static SKBitmap Desenhar(SKBitmap origem, SKRectI de, int largura, int altura, SKRect para)
    {
        var destino = new SKBitmap(new SKImageInfo(largura, altura, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var tela = new SKCanvas(destino);
        tela.Clear(new SKColor(114, 114, 114));
        using var fonte = SKImage.FromBitmap(origem);
        tela.DrawImage(fonte, de, para, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return destino;
    }

    private static InferenceSession Abrir(string modelo)
    {
        using var opcoes = new SessionOptions { IntraOpNumThreads = Math.Min(4, Environment.ProcessorCount), GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
        return new InferenceSession(Path.Combine(AppContext.BaseDirectory, "modelos", modelo), opcoes);
    }

    public void Dispose()
    {
        if (_detector.IsValueCreated) _detector.Value.Dispose();
        if (_ocr.IsValueCreated) _ocr.Value.Dispose();
    }
}

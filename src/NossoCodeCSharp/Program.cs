using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.JSInterop;
using NossoCodeCSharp;

// Protótipo: C# compilando e executando dentro da aba do navegador.
// O Roslyn (o compilador oficial do C#) roda em WebAssembly, compila o
// código da pessoa em memória e o resultado executa no runtime .NET da aba.
// Nada sai do aparelho: sem servidor nosso, sem instalar nada.
public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        await builder.Build().RunAsync();
    }

    private static ImmutableArray<MetadataReference>? _referencias;
    private static TextWriter? _destinoAtual;
    private static TextReader? _entradaAtual;
    private static bool _consoleInstalado;

    private static void InstalarConsole()
    {
        if (_consoleInstalado) return;
        _consoleInstalado = true;
        Console.SetOut(new EscritorDelegado());
        Console.SetError(new EscritorDelegado());
        Console.SetIn(new LeitorDelegado());
    }

    private sealed class EscritorDelegado : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public override void Write(char value) => _destinoAtual?.Write(value);
        public override void Write(string? value) => _destinoAtual?.Write(value);
        public override void WriteLine(string? value) => _destinoAtual?.WriteLine(value);
    }

    private sealed class LeitorDelegado : TextReader
    {
        public override string? ReadLine() => _entradaAtual?.ReadLine();
        public override int Read() => _entradaAtual?.Read() ?? -1;
        public override int Peek() => _entradaAtual?.Peek() ?? -1;
    }

    private static ImmutableArray<MetadataReference> Referencias()
    {
        if (_referencias is { } prontas) return prontas;
        var lista = ImmutableArray.CreateBuilder<MetadataReference>();
        var assembly = typeof(Program).Assembly;
        foreach (var nome in assembly.GetManifestResourceNames())
        {
            if (!nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            using var stream = assembly.GetManifestResourceStream(nome)!;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            lista.Add(MetadataReference.CreateFromImage(ms.ToArray()));
        }
        _referencias = lista.ToImmutable();
        return _referencias.Value;
    }

    // Tradução dos erros mais comuns do compilador. O original em inglês
    // vai junto como detalhe, para quem quiser pesquisar o código CSxxxx.
    private static readonly Dictionary<string, string> Traducoes = new()
    {
        ["CS1002"] = "Faltou um ponto e vírgula (;) no fim da linha.",
        ["CS1001"] = "Faltou um nome aqui (identificador esperado).",
        ["CS1003"] = "Erro de sintaxe: algum símbolo está fora do lugar.",
        ["CS1010"] = "Texto entre aspas não foi fechado na mesma linha.",
        ["CS1056"] = "Caractere inesperado no código.",
        ["CS1513"] = "Faltou fechar uma chave }.",
        ["CS1514"] = "Faltou abrir uma chave {.",
        ["CS1525"] = "Expressão inválida neste ponto do código.",
        ["CS0103"] = "Não achei esse nome no contexto atual. Confira a escrita ou se ele foi declarado antes.",
        ["CS0246"] = "Não achei esse tipo ou namespace. Confira a escrita ou se falta um using.",
        ["CS0117"] = "Esse tipo não tem o membro que você chamou.",
        ["CS1061"] = "Esse objeto não tem o método/propriedade chamado. Confira a escrita.",
        ["CS1501"] = "Nenhuma versão desse método aceita essa quantidade de argumentos.",
        ["CS1503"] = "Um argumento é de tipo incompatível com o que o método espera.",
        ["CS7036"] = "Faltou um argumento obrigatório na chamada.",
        ["CS0029"] = "Não dá para converter esse valor para o tipo esperado.",
        ["CS0019"] = "Esse operador não funciona entre esses dois tipos.",
        ["CS0116"] = "Isso só pode ficar dentro de uma classe/método, não solto no namespace.",
        ["CS0119"] = "Isso é um tipo/método, não um valor que dá para usar assim.",
        ["CS0201"] = "Essa linha não faz nada: falta uma chamada ou atribuição.",
        ["CS0122"] = "Isso é privado e não pode ser acessado daqui.",
        ["CS0115"] = "Não há método para sobrescrever (override) com essa assinatura.",
        ["CS0501"] = "Método sem corpo precisa ser abstract, extern ou partial.",
        ["CS0111"] = "Já existe um membro com esse nome e esses parâmetros.",
        ["CS0101"] = "Já existe um tipo com esse nome neste namespace.",
        ["CS5001"] = "O programa não tem um ponto de entrada (Main ou comandos no topo).",
        ["CS8805"] = "Comandos no topo do arquivo precisam vir antes das declarações de classe.",
        ["CS0021"] = "Não dá para usar colchetes [] neste valor.",
        ["CS0017"] = "Mais de um ponto de entrada (Main) no programa.",
        ["CS0161"] = "Nem todos os caminhos desse método retornam um valor.",
        ["CS0266"] = "Conversão pode perder dados: use uma conversão explícita (cast).",
        ["CS8600"] = "Esse valor pode ser nulo (null) onde não deveria.",
        ["CS8602"] = "Possível acesso a algo nulo (null).",
    };

    [JSInvokable]
    public static async Task<string> ExecutarAsync(string codigo, string entrada)
    {
        var cronometro = Stopwatch.StartNew();
        var diagnosticos = new List<object>();
        var saida = new StringBuilder();
        var ok = false;
        var fase = "compilar";

        try
        {
            var arvore = CSharpSyntaxTree.ParseText(
                codigo,
                new CSharpParseOptions(LanguageVersion.Latest));
            var compilacao = CSharpCompilation.Create(
                "ProgramaDoUsuario",
                new[] { arvore },
                Referencias(),
                new CSharpCompilationOptions(
                    OutputKind.ConsoleApplication,
                    optimizationLevel: OptimizationLevel.Release,
                    concurrentBuild: false, // aba é uma thread só: nada de esperar monitor
                    nullableContextOptions: NullableContextOptions.Disable));

            using var ms = new MemoryStream();
            var resultado = compilacao.Emit(ms);

            foreach (var d in resultado.Diagnostics)
            {
                if (d.Severity != DiagnosticSeverity.Error &&
                    d.Severity != DiagnosticSeverity.Warning) continue;
                var pos = d.Location.GetLineSpan();
                diagnosticos.Add(new
                {
                    linha = pos.StartLinePosition.Line + 1,
                    coluna = pos.StartLinePosition.Character + 1,
                    gravidade = d.Severity == DiagnosticSeverity.Error ? "erro" : "aviso",
                    codigo = d.Id,
                    mensagem = Traducoes.TryGetValue(d.Id, out var t) ? t : d.GetMessage(),
                    original = d.GetMessage(),
                });
            }

            if (!resultado.Success)
            {
                return Json(new
                {
                    ok = false,
                    fase,
                    saida = "",
                    diagnosticos,
                    ms = cronometro.ElapsedMilliseconds,
                });
            }

            fase = "achar o ponto de entrada";
            var entry = compilacao.GetEntryPoint(CancellationToken.None)
                ?? throw new InvalidOperationException("Sem ponto de entrada.");
            var nomeTipo = entry.ContainingType.ToDisplayString();
            var nomeMetodo = entry.Name;

            fase = "carregar o programa compilado";
            var assembly = Assembly.Load(ms.ToArray());
            fase = "localizar o Main";
            var tipo = assembly.GetType(nomeTipo)
                ?? assembly.GetTypes().First(t => t.Name == entry.ContainingType.Name);
            var metodo = tipo.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .First(m => m.Name == nomeMetodo);
            fase = "executar";

            // No navegador, ler Console.In/Out originais lança
            // PlatformNotSupportedException. Instalamos delegados uma vez e
            // trocamos só o destino interno a cada execução.
            InstalarConsole();
            var escritor = new StringWriter();
            _destinoAtual = escritor;
            _entradaAtual = new StringReader(entrada ?? "");
            try
            {
                var args = metodo.GetParameters().Length == 1
                    ? new object[] { Array.Empty<string>() }
                    : null;
                var retorno = metodo.Invoke(null, args);
                if (retorno is Task tarefa) await tarefa;
                ok = true;
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                saida.Append(escritor.ToString());
                saida.AppendLine();
                saida.AppendLine($"💥 O programa quebrou: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
            }
            catch (Exception ex)
            {
                saida.Append(escritor.ToString());
                saida.AppendLine();
                saida.AppendLine($"💥 O programa quebrou: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                _destinoAtual = null;
                _entradaAtual = null;
            }
            if (ok) saida.Append(escritor.ToString());
        }
        catch (Exception ex)
        {
            saida.AppendLine($"💥 Algo deu errado ao {fase}: {ex.GetType().Name}: {ex.Message}");
        }

        return Json(new
        {
            ok,
            fase,
            saida = saida.ToString(),
            diagnosticos,
            ms = cronometro.ElapsedMilliseconds,
        });
    }

    // JSON montado à mão para não puxar System.Text.Json inteiro só para isso.
    private static string Json(object valor)
    {
        var sb = new StringBuilder();
        Escrever(sb, valor);
        return sb.ToString();
    }

    private static void Escrever(StringBuilder sb, object? valor)
    {
        switch (valor)
        {
            case null: sb.Append("null"); break;
            case bool b: sb.Append(b ? "true" : "false"); break;
            case long l: sb.Append(l); break;
            case int i: sb.Append(i); break;
            case string s: EscreverTexto(sb, s); break;
            case System.Collections.IEnumerable lista:
                sb.Append('[');
                var primeiro = true;
                foreach (var item in lista)
                {
                    if (!primeiro) sb.Append(',');
                    primeiro = false;
                    Escrever(sb, item);
                }
                sb.Append(']');
                break;
            default:
                sb.Append('{');
                var props = valor.GetType().GetProperties();
                for (var i = 0; i < props.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    EscreverTexto(sb, props[i].Name);
                    sb.Append(':');
                    Escrever(sb, props[i].GetValue(valor));
                }
                sb.Append('}');
                break;
        }
    }

    private static void EscreverTexto(StringBuilder sb, string texto)
    {
        sb.Append('"');
        foreach (var c in texto)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append($"\\u{(int)c:x4}");
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}

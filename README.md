# Nosso Code — protótipo C# no navegador

**Teste aqui: https://ederdandan.github.io/nosso-code-csharp/**

C# de verdade compilando e executando **dentro da aba**: o compilador oficial
(Roslyn) e o runtime .NET 10 rodam em WebAssembly no aparelho. Sem servidor,
sem instalar nada no PC ou celular — o código não sai da aba.

Protótipo para validação (dezembro de 2026), separado do
[Nosso Code](https://ederdandan.github.io/nosso-code/)
([repo](https://github.com/ederdandan/nosso-code)), o editor da família
Nosso PDF / Nossa Arte. Se aprovar, a ideia é integrar: baixar o motor C#
sob demanda, só quando a pessoa mandar executar um arquivo `.cs`.

## Como testar

1. Abra o endereço acima e espere o botão **Executar** habilitar — a tela
   mostra quanto baixou e quanto demorou a primeira carga.
2. Execute o **Olá mundo**, depois execute de novo e sinta a diferença
   (primeira compilação esquenta o compilador; depois é quase instantâneo).
3. Rode os exemplos **Pessoa/Conta**, **LINQ** e **async**; no
   **Erro de propósito**, leia os diagnósticos em português, clique num erro
   para ir à linha, corrija e reexecute.

## O que funciona / não funciona

Funciona: console, classes/herança/interfaces, coleções, LINQ, texto, datas,
matemática, `async/await` + `Task.Delay`, entrada simulada
(`Console.ReadLine` pelo campo), erros de compilação com linha em português
e clique para ir à linha, reexecutar sem recarregar.

Não funciona: arquivos/pastas do PC, NuGet arbitrário, ASP.NET/servidor,
depurar com breakpoint, rede livre, threads de verdade. Loop infinito trava
a aba (fechar e reabrir). Números saem no formato invariant (`1,160.00`) —
sem dados de cultura pt-BR neste protótipo. Só um arquivo por vez
(`Program.cs`), sem projeto `.csproj`. Para projeto .NET de verdade com o
SDK da máquina, o caminho continua sendo um programa local (Companion).

## Medidas (Chromium headless, servidor local com brotli)

| Medida | Valor |
|---|---|
| Download da primeira carga | **10,2 MB** em ~207 arquivos |
| Tempo até o .NET ficar pronto (rede local) | **~2,1 s** |
| Primeira compilação + execução | **~2,0 s** |
| Compilar + executar depois de quente | **~60–100 ms** |

Medido no GitHub Pages (gzip, não brotli): a primeira carga baixa
**13,05 MB** nos 208 arquivos que a aba pede de fato. Depois o cache do
navegador evita baixar de novo.

## Como é feito

- Hospedeiro Blazor WebAssembly só para carregar o runtime .NET na aba;
  interface em HTML/JS comum (`src/NossoCodeCSharp/wwwroot/index.html`).
- Roslyn (`Microsoft.CodeAnalysis.CSharp`, MIT) compila o código em memória
  contra assemblies de referência do .NET 10 embutidos
  (`src/NossoCodeCSharp/refs/`); o resultado executa no runtime da aba, com
  `Console` capturado e diagnósticos traduzidos para português.
- Sem trimming/AOT de propósito: o código da pessoa pode usar qualquer API
  pública. O preço é o tamanho do download.
- A raiz deste repo é o site publicado (arquivos do `dist/` sem os
  `.br`/`.gz` duplicados — o Pages comprime sozinho). A fonte está em
  `src/` (sem `bin/`/`obj/`).
- Licenças: .NET, Blazor e Roslyn são MIT (Microsoft).

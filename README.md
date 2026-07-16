# 📦 Monitor de Memória Inteligente

Ferramenta Windows que varre uma pasta ou disco e, pasta por pasta, **julga com apoio de IA local se o conteúdo é útil ou candidato a exclusão** — trazendo contexto e justificativa, não só o tamanho ocupado. Vai além de um simples "explorador de espaço em disco": não é só _o que_ está ocupando espaço, é _se vale a pena manter_.

Nunca apaga nada sozinho. Sempre lista candidatos, pede confirmação explícita e move para uma quarentena reversível antes de qualquer exclusão definitiva.

## Como funciona

```
Scanner (varredura recursiva) → Pré-filtro heurístico (heuristics.json)
                                        │
                              ┌─────────┴─────────┐
                         lixo provável       segue para IA
                        (sem custo de IA)          │
                                            Ollama (julgamento local)
                                                    │
                                  ┌─────────────────┼─────────────────┐
                                útil          lixo provável        ambíguo
                                  │                 │                   │
                                  └─────────────────┴── modo interativo? ── pergunta ao usuário
                                                    │
                                          grava em SQLite (aprendizado incremental)
                                                    │
                                     relatório final → candidatos a exclusão → quarentena
```

1. Você aponta uma raiz (uma pasta ou um disco inteiro).
2. O motor varre recursivamente, resolve os casos óbvios por heurística (`node_modules`, `.git`, caches de navegador, etc.) sem gastar IA, e manda o resto para um modelo local (Ollama) julgar com base em metadados agregados — **nunca o conteúdo bruto dos arquivos**.
3. Você recebe um relatório ordenado por espaço recuperável, ou é interrompido pasta a pasta em casos ambíguos (modo interativo).
4. Você revisa os candidatos e confirma explicitamente o que quer excluir — que vai para uma quarentena local, não para o limbo.

## Stack

| Camada | Tecnologia |
|---|---|
| Linguagem/runtime | C# / .NET 8 |
| IA de julgamento | [Ollama](https://ollama.com) rodando localmente (modelo padrão: `mistral`) |
| Persistência | SQLite (via Dapper) |
| Regras heurísticas | `config/heuristics.json`, editável sem recompilar |
| Interfaces | CLI provisória + API HTTP local (para consumo por uma futura UI) |
| Plataforma | Windows |

## Estrutura do projeto

```
src/
├── MonitorMemoria.Core/          # Scanner de diretórios, modelos de domínio, matching de regras
├── MonitorMemoria.Heuristica/    # Pré-filtro heurístico (heuristics.json)
├── MonitorMemoria.IA/            # Cliente Ollama, prompt, parsing de veredito
├── MonitorMemoria.Dados/         # Persistência SQLite (Dapper)
├── MonitorMemoria.Orquestrador/  # Pipeline completa (scanner → heurística → IA → decisão) + exclusão/quarentena
├── MonitorMemoria.Cli/           # CLI provisória (scan <caminho> --modo=relatorio|interativo)
└── MonitorMemoria.Api/           # API HTTP local para uma futura interface gráfica

config/heuristics.json            # Regras heurísticas conhecidas (externo, versionável)
docs/api-contract.md              # Contrato completo da API HTTP
tests/MonitorMemoria.Tests/       # Suíte de testes (contra arquivos, SQLite e Ollama reais — sem mocks, salvo exceções pontuais)
```

## Como rodar

**Pré-requisitos:**
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Ollama](https://ollama.com) instalado e rodando localmente, com o modelo `mistral` baixado:
  ```
  ollama pull mistral
  ```

**Build e testes:**
```bash
dotnet build
dotnet test
```

**CLI:**
```bash
dotnet run --project src/MonitorMemoria.Cli -- scan "C:\caminho\para\analisar" --modo=relatorio
```

Modos disponíveis: `--modo=relatorio` (roda tudo e mostra um relatório final) ou `--modo=interativo` (pausa e pergunta em casos ambíguos). Use `--config=<caminho>` para apontar um `heuristics.json` alternativo.

**API HTTP local** (para integração com uma UI):
```bash
dotnet run --project src/MonitorMemoria.Api
```
Sobe em `http://127.0.0.1:5179` (loopback apenas). Contrato completo dos endpoints em [`docs/api-contract.md`](docs/api-contract.md).

## Segurança e reversibilidade

- Exclusão **nunca é automática** — sempre lista candidatos e exige confirmação explícita.
- Nada é apagado de verdade: itens confirmados são movidos para uma pasta de quarentena oculta (`{unidade}:\$MonitorMemoria.Quarentena\`) na mesma unidade, via renomeação atômica (rápida mesmo para pastas grandes).
- Toda tentativa de exclusão (sucesso ou falha) fica registrada no banco local.
- Metadados de pastas (tamanho, extensões, datas) são enviados ao modelo de IA — nunca o conteúdo dos arquivos.

## Status

Motor completo (scanner, heurística, IA, persistência, orquestrador, exclusão/quarentena), CLI provisória e API HTTP local já implementados e validados manualmente contra pastas reais. A interface gráfica final ainda não existe — a API HTTP local (`MonitorMemoria.Api`) foi construída para servir de backend a ela.

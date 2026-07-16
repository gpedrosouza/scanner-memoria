# 📦 VAULT — Monitor de Memória Inteligente

> Documento de memória de longo prazo do projeto. Atualizar ao fim de cada sessão de desenvolvimento.
> Sempre forneça este arquivo ao Claude Code no início de qualquer sessão de trabalho.
> Última atualização: planejamento inicial

---

## 1. VISÃO DO PRODUTO

Software Windows que ajuda a monitorar e diagnosticar o uso de memória/disco indo além de uma simples listagem de pastas e aplicativos (como ferramentas convencionais fazem). O diferencial é que o software **abre pasta por pasta e julga, com apoio de IA local, se o conteúdo é útil ou é candidato a exclusão** — trazendo contexto e justificativa, não só tamanho.

**Fluxo de uso esperado pelo usuário final:**
1. Aponta uma raiz para varredura (ex: um disco ou pasta específica)
2. O software varre recursivamente, filtra o óbvio por heurística, e manda o resto para julgamento de IA
3. Usuário recebe um relatório (ou é interrompido interativamente em casos ambíguos)
4. Usuário revisa candidatos a exclusão e confirma o que deletar

**MVP:** motor completo (scanner + heurística + IA + persistência), sem interface gráfica ainda — a UI vem depois, construída no Claude Design, consumindo o engine como backend.

---

## 2. STACK E DECISÕES TÉCNICAS

| Camada | Escolha | Rationale |
|---|---|---|
| Linguagem/runtime | C# / .NET | Preferência do usuário; nativo para Windows, boa performance de I/O |
| IA de julgamento | Ollama (modelo local) | Sem custo por chamada, roda offline, preferência explícita do usuário sobre API paga |
| Persistência de estado | SQLite | Leve, sem servidor, ideal para app desktop single-user |
| Regras heurísticas | Arquivo `heuristics.json` externo | Conhecimento de domínio, não estado do usuário — editável sem recompilar, versionável no Git |
| Interface gráfica | Fora de escopo do engine — Claude Design, depois | Engine deve expor uma interface limpa (CLI ou lib) para não acoplar UI ao core |
| Plataforma alvo | Windows | Prioridade definida pelo usuário |
| Papel do usuário | Agente de planejamento (não codifica) | Quem implementa é o Claude Code — este vault é o elo de contexto entre sessões |

### Decisões de negócio já fechadas
- Threshold mínimo de tamanho de pasta para entrar em análise: **5MB**
- Julgamento vem de IA (não heurística pura) — heurística serve só de pré-filtro para casos óbvios
- Dois modos de operação: **relatório final** e **interativo pasta a pasta**, configurável
- Exclusão nunca é automática — sempre **recomenda + pede confirmação**
- Nunca envia conteúdo bruto de arquivo para a IA, só metadados agregados (performance + privacidade)

---

## 3. ARQUITETURA EM MÓDULOS

```
Scanner Engine → Pré-filtro heurístico (heuristics.json)
                       │
              ┌────────┴────────┐
        lixo_provável      segue para IA
        (sem custo IA)           │
                          Ollama (julgamento)
                                  │
                    ┌─────────────┼─────────────┐
                  útil      lixo_provável    ambíguo
                    │             │               │
                    └─────────────┴───── Modo interativo? ──── pergunta ao usuário
                                  │                                    │
                         Grava em SQLite ←───────────────────────────┘
                                  │
                      Relatório final / Ação de exclusão
```

### 3.1 Scanner Engine
- Percorre recursivamente o sistema de arquivos a partir de uma raiz configurável
- Paraleliza a varredura (`Parallel.ForEach` / `Task`) para performance em discos grandes
- Coleta por pasta: tamanho total, contagem de arquivos, extensões predominantes, `CreationTime`, `LastWriteTime`, `LastAccessTime`, atributos (oculto/sistema/somente leitura)
- Só entra na pipeline pastas com **5MB+**
- Saída: árvore de objetos serializável (JSON)

### 3.2 Pré-filtro heurístico
- Consome `heuristics.json` com padrões conhecidos (`node_modules`, `.git`, `__pycache__`, `bin`/`obj`, cache de navegador, `AppData\Local\Temp`, `$RECYCLE.BIN`, etc.)
- Classifica direto sem gastar IA em casos óbvios

**Formato do `heuristics.json`:**
```json
{
  "version": "1.0",
  "regras": [
    {
      "padrao": "node_modules",
      "tipo": "nome_pasta",
      "classificacao": "lixo_provavel",
      "motivo": "Dependências reinstaláveis via npm install"
    },
    {
      "padrao": "AppData/Local/Temp",
      "tipo": "caminho",
      "classificacao": "lixo_provavel",
      "motivo": "Pasta temporária do sistema"
    }
  ]
}
```

### 3.3 Motor de julgamento (Ollama local)
- Para pastas que passaram do pré-filtro, monta prompt estruturado com a ficha de metadados
- Pede veredito em JSON:
```json
{
  "categoria": "util | lixo_provavel | ambiguo",
  "confianca": 0.0,
  "justificativa": "texto curto"
}
```
- Nunca envia conteúdo bruto de arquivo
- Modelo específico (Llama 3.1 8B, Mistral, etc.) a validar empiricamente na Fase 3

### 3.4 Orquestrador
- Modo relatório: roda pipeline inteira e gera relatório ordenado por espaço recuperável
- Modo interativo: pausa em `ambiguo` e pergunta ao usuário
- Configurável via arquivo de config ou parâmetro de execução
- Respostas do modo interativo alimentam o SQLite (aprendizado incremental)

### 3.5 Estado do usuário (SQLite)

Schema inicial sugerido (refinar na Fase 4):
```sql
CREATE TABLE pastas_revisadas (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    caminho TEXT NOT NULL,
    classificacao_final TEXT NOT NULL, -- util | lixo_provavel | ambiguo
    data_revisao DATETIME NOT NULL,
    origem_decisao TEXT NOT NULL -- 'heuristica' | 'ia' | 'usuario'
);

CREATE TABLE preferencias_usuario (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    padrao TEXT NOT NULL,
    classificacao_forcada TEXT NOT NULL
);

CREATE TABLE execucoes (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    data DATETIME NOT NULL,
    total_pastas_analisadas INTEGER,
    espaco_recuperavel_mb REAL,
    espaco_recuperado_mb REAL
);
```

### 3.6 Ação de exclusão
- Nunca deleta diretamente — sempre lista candidatos + confirmação explícita
- **Decisão da Fase 6 (sessão 8): move para quarentena, nunca apaga de verdade.** Quarentena fica em
  `{unidade}:\$MonitorMemoria.Quarentena\` (uma pasta oculta na raiz da MESMA unidade do item original,
  para que a movimentação seja um `Directory.Move` atômico de metadados — rápido mesmo para pastas
  enormes — em vez de copiar+apagar entre volumes). Cada tentativa (sucesso ou falha) é logada na
  tabela `itens_quarentena` (seção 3.5). Não existe ainda um comando de "restaurar" ou "esvaziar
  quarentena definitivamente" — fica como próximo passo natural, não implementado nesta sessão.

---

## 4. ESTRUTURA DE PASTAS PROPOSTA

```
monitor-memoria/
├── src/
│   ├── MonitorMemoria.Core/          # Scanner, modelos de domínio
│   │   ├── Scanner/
│   │   ├── Models/
│   │   ├── Regras/
│   │   └── MonitorMemoria.Core.csproj
│   ├── MonitorMemoria.Heuristica/    # Pré-filtro + leitura do heuristics.json
│   ├── MonitorMemoria.IA/            # Cliente Ollama + prompts + parsing de veredito
│   ├── MonitorMemoria.Dados/         # SQLite (Dapper) + schema
│   ├── MonitorMemoria.Orquestrador/  # Pipeline, modos relatório/interativo, Exclusao/
│   ├── MonitorMemoria.Cli/           # Ponto de entrada CLI (interface provisória até a UI)
│   └── MonitorMemoria.Api/           # API HTTP local (Fase 8) — interface para a futura UI
├── config/
│   └── heuristics.json
├── docs/
│   └── api-contract.md               # Contratos da API HTTP (Fase 8)
├── tests/
│   └── MonitorMemoria.Tests/
├── VAULT.md
└── MonitorMemoria.sln
```

---

## 5. FASES DE DESENVOLVIMENTO

> Marcar `[x]` conforme concluído. Cada fase deve terminar com o vault atualizado na seção 9.

### Fase 0 — Setup do projeto
- [x] Criar solution `.sln` e estrutura de projetos conforme seção 4
- [x] Configurar `.gitignore` para .NET
- [x] Criar `heuristics.json` inicial com regras básicas (seção 3.2)
- [x] Validar que o Ollama está instalado e acessível localmente na máquina de desenvolvimento

### Fase 1 — Scanner Engine
- [x] Implementar varredura recursiva de diretórios com `System.IO`
- [x] Coletar metadados por pasta (tamanho, contagem de arquivos, extensões, datas, atributos)
- [x] Aplicar paralelismo (`Parallel.ForEach`/`Task`) com controle de grau de paralelismo configurável
- [x] Aplicar threshold de 5MB — descartar pastas abaixo disso antes de seguir na pipeline
- [x] Serializar saída como JSON (árvore de pastas + metadados)
- [x] Testar em diretório grande real e medir tempo de execução

### Fase 2 — Pré-filtro heurístico
- [x] Implementar leitura/parsing do `heuristics.json`
- [x] Implementar matching por nome de pasta e por caminho (regras `tipo: nome_pasta` vs `tipo: caminho`)
- [x] Classificar pastas que batem com regra sem enviar à IA
- [x] Testar cobertura: rodar contra uma máquina de dev real e conferir quantas pastas são resolvidas só pela heurística

### Fase 3 — Motor de julgamento com Ollama
- [x] Escolher e instalar modelo Ollama (testar Llama 3.1 8B e Mistral, comparar latência/qualidade)
- [x] Implementar cliente HTTP para a API local do Ollama
- [x] Montar template de prompt estruturado a partir da ficha de metadados da pasta
- [x] Implementar parsing robusto do JSON de resposta (com fallback se o modelo alucinar formato)
- [x] Testar com lote de pastas reais e validar qualidade dos vereditos

### Fase 4 — Persistência (SQLite)
- [x] Criar schema conforme seção 3.5 (ou schema refinado)
- [x] Implementar camada de acesso a dados (EF Core ou Dapper — decidir na fase)
- [x] Implementar gravação de `pastas_revisadas` a cada execução
- [x] Implementar leitura/aplicação de `preferencias_usuario` (regras aprendidas) antes do pré-filtro heurístico
- [x] Implementar registro de `execucoes` com métricas agregadas

### Fase 5 — Orquestrador (modos relatório e interativo)
- [x] Implementar pipeline completa: scanner → heurística → preferências salvas → IA → decisão
- [x] Implementar modo relatório (execução completa, sem interrupção, saída final agregada)
- [x] Implementar modo interativo (pausa em `ambiguo`, pergunta ao usuário via CLI provisória)
- [x] Implementar gravação de decisões do modo interativo como novas `preferencias_usuario`
- [x] Config para alternar entre os modos

### Fase 6 — Ação de exclusão
- [x] Implementar geração de lista de candidatos a exclusão (ordenada por espaço recuperável)
- [x] Implementar confirmação explícita antes de qualquer exclusão
- [x] Avaliar e decidir: implementar quarentena temporária antes da exclusão definitiva
- [x] Implementar exclusão real (ou mover para quarentena) com logging da ação

### Fase 7 — Interface CLI provisória
- [x] Implementar comandos básicos: `scan <caminho>`, `--modo=relatorio|interativo`, `--config=heuristics.json`
- [x] Exibir relatório final formatado no terminal
- [x] Validar fluxo ponta a ponta manualmente

### Fase 8 — Preparação para a UI (Claude Design)
- [x] Definir e documentar a interface que a futura UI vai consumir (API HTTP local, named pipes, ou biblioteca referenciada diretamente)
- [x] Expor endpoints/métodos claros: iniciar varredura, consultar progresso, listar candidatos, confirmar exclusão
- [x] Documentar contratos de dados (schemas JSON de entrada/saída) para o Claude Design consumir sem ambiguidade

---

## 6. PONTOS EM ABERTO (decidir durante a implementação)

- ~~Qual modelo Ollama específico usar~~ — **decidido na Fase 3 (sessão 5): `mistral`**, ver seção 9
- ~~ORM: EF Core vs Dapper para o SQLite~~ — **decidido na Fase 4 (sessão 6): Dapper**, ver seção 9
- ~~Formato exato da interface para a futura UI~~ — **decidido na Fase 8 (sessão 10): API HTTP local**, ver seção 9 e `docs/api-contract.md`
- Estratégia de cache: pastas com `LastWriteTime` inalterado não precisam ser reanalisadas pela IA — **ainda não implementada** (as duas fases sugeridas, 3 e 5, já passaram sem essa decisão ser tomada; não bloqueou nenhuma delas, mas fica como possível otimização futura, ex.: ao lado da Fase 6 ou depois)
- Tratamento de erros de permissão em pastas de sistema Windows que exigem elevação — decidir na Fase 1
- ~~Se e como implementar a pasta de quarentena~~ — **decidido na Fase 6 (sessão 8): sim, quarentena por unidade (`{unidade}:\$MonitorMemoria.Quarentena`)**, ver seção 9

---

## 7. RISCOS E MITIGAÇÕES

| Risco | Mitigação |
|---|---|
| Modelo Ollama lento demais em volumes grandes de pastas | Pré-filtro heurístico reduz volume antes de chegar à IA; considerar cache por `LastWriteTime` |
| Modelo alucina formato de resposta (JSON malformado) | Parsing defensivo com retry e fallback para `ambiguo` |
| Exclusão acidental de dado importante | Nunca deletar direto; confirmação explícita; avaliar quarentena temporária |
| Pastas de sistema exigindo elevação de permissão | Capturar exceções de acesso negado e marcar como "não analisado" em vez de falhar a execução inteira |
| Acoplamento entre engine e UI dificultando integração futura | Definir contrato de interface já na Fase 8, antes de começar a UI no Claude Design |

---

## 8. PROMPTS PARA CLAUDE CODE

> Copie e cole cada prompt no Claude Code na ordem das fases. Sempre forneça o VAULT.md junto ao iniciar uma nova sessão.

### 🔧 PROMPT DE CONTEXTO (usar no início de toda sessão)

```
Leia o arquivo VAULT.md antes de qualquer ação. Ele contém a visão do produto,
stack, arquitetura, decisões técnicas e o estado atual do projeto (seção 9).
Não assuma nada que não esteja no vault — se precisar de uma decisão que
está na seção "Pontos em aberto", pare e pergunte antes de prosseguir.
Ao terminar a tarefa desta sessão, atualize a seção 9 (Contexto de Sessões
Anteriores) com o que foi feito, decisões tomadas nesta sessão, e o próximo passo.
```

---

### FASE 0 — Setup do projeto

```
Contexto: leia o VAULT.md.

Tarefa: implemente a Fase 0 (Setup do projeto).

O que fazer:
1. Crie a solution .NET e a estrutura de projetos conforme a seção 4 do vault
   (MonitorMemoria.Core, .Heuristica, .IA, .Dados, .Orquestrador, .Cli, tests)
2. Configure um .gitignore adequado para .NET
3. Crie o config/heuristics.json inicial com as regras básicas descritas na
   seção 3.2 do vault (node_modules, .git, __pycache__, bin/obj, cache de
   navegador, AppData/Local/Temp, $RECYCLE.BIN)
4. Verifique se o Ollama está instalado e acessível localmente — documente
   como validar isso (ex: curl na API local do Ollama)
5. Atualize a seção 9 do vault ao final
```

---

### FASE 1 — Scanner Engine

```
Contexto: leia o VAULT.md, especialmente a seção 3.1.

Tarefa: implemente o Scanner Engine no projeto MonitorMemoria.Core.

O que fazer:
1. Implemente varredura recursiva de diretórios coletando os metadados
   descritos na seção 3.1 (tamanho, contagem de arquivos, extensões
   predominantes, datas, atributos)
2. Aplique paralelismo com grau configurável
3. Aplique o threshold de 5MB — pastas abaixo disso não entram na árvore
   de saída
4. Serialize a saída como JSON representando a árvore de pastas
5. Escreva testes contra um diretório real de teste e reporte o tempo
   de execução
6. Atualize a seção 9 do vault ao final, incluindo quaisquer decisões
   tomadas sobre tratamento de erro de permissão (pastas de sistema)
```

---

### FASE 2 — Pré-filtro heurístico

```
Contexto: leia o VAULT.md, especialmente a seção 3.2.

Tarefa: implemente o Pré-filtro heurístico no projeto MonitorMemoria.Heuristica.

O que fazer:
1. Implemente leitura/parsing do config/heuristics.json
2. Implemente matching por nome de pasta (tipo: nome_pasta) e por caminho
   completo (tipo: caminho)
3. Classifique pastas que batem com alguma regra sem enviar para a IA
4. Rode contra uma árvore de pastas real de desenvolvimento e reporte
   quantas pastas foram resolvidas só pela heurística (cobertura)
5. Atualize a seção 9 do vault ao final
```

---

### FASE 3 — Motor de julgamento com Ollama

```
Contexto: leia o VAULT.md, especialmente a seção 3.3.

Tarefa: implemente o motor de julgamento via Ollama no projeto MonitorMemoria.IA.

O que fazer:
1. Teste ao menos dois modelos Ollama (ex: Llama 3.1 8B e Mistral) e compare
   latência e qualidade de resposta — registre os resultados no vault
2. Implemente cliente HTTP para a API local do Ollama
3. Monte o template de prompt estruturado a partir da ficha de metadados
   da pasta (nunca envie conteúdo bruto de arquivo)
4. Implemente parsing robusto do JSON de resposta, com fallback para
   'ambiguo' se o modelo retornar formato inválido
5. Teste contra um lote de pastas reais e avalie qualidade dos vereditos
6. Atualize a seção 9 do vault ao final, incluindo a decisão final de
   qual modelo usar e por quê
```

---

### FASE 4 — Persistência (SQLite)

```
Contexto: leia o VAULT.md, especialmente a seção 3.5.

Tarefa: implemente a camada de persistência no projeto MonitorMemoria.Dados.

O que fazer:
1. Decida entre EF Core e Dapper e justifique a escolha no vault
2. Crie o schema conforme a seção 3.5 (ou refine se necessário, documentando
   a mudança)
3. Implemente gravação de pastas_revisadas a cada execução
4. Implemente leitura e aplicação de preferencias_usuario antes do
   pré-filtro heurístico (preferências do usuário têm prioridade)
5. Implemente registro de execucoes com métricas agregadas
6. Atualize a seção 9 do vault ao final
```

---

### FASE 5 — Orquestrador (modos relatório e interativo)

```
Contexto: leia o VAULT.md, especialmente a seção 3.4.

Tarefa: implemente o Orquestrador no projeto MonitorMemoria.Orquestrador.

O que fazer:
1. Implemente a pipeline completa: scanner → heurística → preferências
   salvas → IA → decisão final
2. Implemente o modo relatório (execução completa, saída final agregada)
3. Implemente o modo interativo (pausa em 'ambiguo', pergunta ao usuário)
4. Implemente gravação das decisões do modo interativo como novas
   preferencias_usuario
5. Implemente configuração para alternar entre os dois modos
6. Atualize a seção 9 do vault ao final
```

---

### FASE 6 — Ação de exclusão

```
Contexto: leia o VAULT.md, especialmente a seção 3.6.

Tarefa: implemente a ação de exclusão.

O que fazer:
1. Implemente geração de lista de candidatos a exclusão, ordenada por
   espaço recuperável
2. Implemente confirmação explícita obrigatória antes de qualquer exclusão
3. Decida e documente no vault: implementar quarentena temporária antes
   da exclusão definitiva, ou exclusão direta pós-confirmação
4. Implemente a exclusão (ou movimentação para quarentena) com logging
5. Atualize a seção 9 do vault ao final
```

---

### FASE 7 — Interface CLI provisória

```
Contexto: leia o VAULT.md.

Tarefa: implemente uma CLI provisória no projeto MonitorMemoria.Cli.

O que fazer:
1. Implemente comandos: scan <caminho>, --modo=relatorio|interativo,
   --config=heuristics.json
2. Exiba o relatório final formatado no terminal
3. Valide o fluxo ponta a ponta manualmente rodando contra uma pasta real
4. Atualize a seção 9 do vault ao final
```

---

### FASE 8 — Preparação para a UI (Claude Design)

```
Contexto: leia o VAULT.md.

Tarefa: prepare o engine para consumo futuro por uma UI construída no
Claude Design.

O que fazer:
1. Defina e documente a interface exposta (API HTTP local, named pipes,
   ou biblioteca referenciada diretamente) — justifique a escolha
2. Exponha endpoints/métodos claros: iniciar varredura, consultar
   progresso, listar candidatos, confirmar exclusão
3. Documente os contratos de dados (schemas JSON de entrada/saída) em
   um arquivo separado (ex: docs/api-contract.md) para o Claude Design
   consumir sem ambiguidade
4. Atualize a seção 9 do vault ao final
```

---

## 9. CONTEXTO DE SESSÕES ANTERIORES

> Preencher ao fim de cada sessão com: o que foi feito, decisões tomadas, próximo passo.

### Sessão 1 — Planejamento
- Definida visão do produto, stack completa e arquitetura em módulos
- Definidas decisões de negócio: threshold de 5MB, julgamento via IA local (Ollama), dois modos (relatório/interativo), exclusão nunca automática, regras heurísticas em JSON externo, estado em SQLite
- Vault criado com fases de desenvolvimento e prompts para o Claude Code
- **Próximo passo:** iniciar Fase 0 — setup do projeto e estrutura de pastas

### Sessão 2 — Fase 0: Setup do projeto
- **Ambiente da máquina de dev:** nenhuma ferramenta estava instalada previamente.
  - .NET SDK: não existia (só um stub de `dotnet.exe`). Instalado **.NET SDK 8.0.423** via `winget install Microsoft.DotNet.SDK.8`, no local padrão `C:\Program Files\dotnet` (usuário optou por não mover para D: — SDK é pequeno, ~500MB-1GB, e o instalador não suporta destino customizado via winget).
  - Ollama: não existia. Instalado manualmente via installer oficial (`OllamaSetup.exe`, Inno Setup) com `/VERYSILENT /DIR=D:\Ollama` — **binários em `D:\Ollama`** (decisão explícita do usuário, por causa de pouco espaço livre em C:, que tinha só ~16,9GB livres no início da sessão).
  - Variável de ambiente de usuário **`OLLAMA_MODELS=D:\Ollama\models`** criada, para que os modelos baixados nas próximas fases (Fase 3) fiquem em D:, não em C:. Serviço reiniciado (`ollama.exe serve`) após a mudança para validar que a env var é respeitada por processos novos.
  - Validado que a API local do Ollama responde: `curl http://localhost:11434/api/tags` → `{"models":[]}` (HTTP 200). Nenhum modelo baixado ainda — fica para a Fase 3.
  - Instalador do Ollama (1,4GB) baixado em `Downloads` foi apagado após a instalação para não desperdiçar espaço em C.
- **Estrutura do projeto criada** conforme seção 4 do vault:
  - `MonitorMemoria.sln` na raiz
  - `src/MonitorMemoria.Core` (classlib) — com subpastas `Scanner/` e `Models/` já criadas (vazias, prontas para a Fase 1)
  - `src/MonitorMemoria.Heuristica` (classlib) — referencia `Core`
  - `src/MonitorMemoria.IA` (classlib) — referencia `Core`
  - `src/MonitorMemoria.Dados` (classlib) — referencia `Core`
  - `src/MonitorMemoria.Orquestrador` (classlib) — referencia `Core`, `Heuristica`, `IA`, `Dados`
  - `src/MonitorMemoria.Cli` (console app) — referencia `Orquestrador`
  - `tests/MonitorMemoria.Tests` (xUnit) — referencia todos os projetos de `src/`
  - Todos os projetos têm um `Class1.cs`/`Program.cs`/`UnitTest1.cs` placeholder gerado pelo template `dotnet new` — a substituir na Fase 1 em diante.
  - `dotnet build` validado com sucesso: 7/7 projetos compilam, 0 erros, 0 avisos.
- **`.gitignore`** criado cobrindo `bin/`/`obj/`, artefatos de teste, NuGet, bancos SQLite locais (`*.db`, `*.sqlite`), configs locais/segredos, e a pasta `.obsidian/` (não é código).
- **`config/heuristics.json`** criado com as regras da seção 3.2, incluindo uma adição não prevista explicitamente no vault: regra para `.git` classificada como `util` (para nunca ser sugerida como lixo) e uma regra `ambiguo` para perfis do Firefox (contêm cache + dados de usuário misturados). Essas duas regras extras não estavam no vault original — sinalizar caso o usuário prefira removê-las ou ajustá-las.
- **Nenhuma decisão da seção 6 (Pontos em aberto) foi tomada nesta sessão** — Fase 0 não exigiu nenhuma delas.
- **Próximo passo:** iniciar Fase 1 — Scanner Engine (varredura recursiva, coleta de metadados, paralelismo, threshold de 5MB, serialização em JSON) no projeto `MonitorMemoria.Core`.

### Sessão 3 — Fase 1: Scanner Engine
- **Modelos criados** em `src/MonitorMemoria.Core/Models/`: `NodoPasta` (nó da árvore de saída: caminho, tamanho total, contagem de arquivos, extensões predominantes, datas, atributos, flag `AcessoNegado`, subpastas) e `ContagemExtensao` (extensão, quantidade, bytes).
- **Scanner criado** em `src/MonitorMemoria.Core/Scanner/`:
  - `OpcoesVarredura`: threshold (padrão 5MB), grau de paralelismo (padrão `Environment.ProcessorCount`), quantidade de extensões predominantes a reter (padrão 5) — tudo configurável via construtor/`init`.
  - `VarredorDiretorios`: varre recursivamente; agrega tamanho/contagem/extensões **de baixo para cima** (cada pasta soma seus próprios arquivos + todas as subpastas, incluindo as que acabam podadas da árvore de saída — o agregado do pai nunca perde informação por causa da poda do filho).
  - `SerializadorArvore`: serializa `NodoPasta` em JSON (camelCase, indentado).
- **Decisões de implementação tomadas nesta sessão** (nenhuma delas estava na seção 6 "Pontos em aberto" — são detalhes de implementação dentro do escopo já definido da Fase 1):
  - **Tratamento de erro de permissão** (era um ponto explícito da seção 6 para decidir na Fase 1): segui a mitigação já sugerida na seção 7 do vault — captura `UnauthorizedAccessException`/`IOException` ao ler atributos, listar arquivos ou listar subpastas; marca a pasta com `AcessoNegado = true` (tamanho/contagem zerados dali) e a varredura **continua normalmente** para as demais pastas, sem derrubar a execução inteira. Validado com teste que nega ACL de uma subpasta real e confirma que a pasta irmã é varrida normalmente.
  - **Pastas com `AcessoNegado` sempre aparecem na árvore de saída, independente do threshold de 5MB** — como o tamanho é desconhecido (não analisado), a poda por tamanho não se aplica; o usuário/IA precisa ver que aquela pasta existe e não pôde ser lida.
  - **A raiz apontada pelo usuário é sempre incluída na saída**, mesmo que fique abaixo de 5MB — o threshold só poda subpastas, nunca o alvo explícito da varredura.
  - **"Extensões predominantes" são agregadas recursivamente por toda a subárvore** (não só arquivos diretos da pasta) e ordenadas por espaço ocupado (bytes), não por contagem — mais útil para o caso de uso de "monitor de disco". Ex.: reescrever isso na Fase 3 se o modelo de IA achar a métrica pouco informativa.
  - **Paralelismo**: usa `Parallel.ForEach` com `MaxDegreeOfParallelism` configurável, mas só entra em modo paralelo quando uma pasta tem mais de 1 subpasta — cadeias longas de pasta única (comuns em `AppData\Local\...`) são percorridas sequencialmente para não empilhar `Parallel.ForEach` aninhado sem necessidade.
  - **Atributos coletados**: apenas Oculto/Sistema/SomenteLeitura da própria pasta (não agregados), conforme literal da seção 3.1. Datas (`CreationTime`/`LastWriteTime`/`LastAccessTime`) também são da própria pasta, em UTC.
- **Testes** em `tests/MonitorMemoria.Tests/VarredorDiretoriosTests.cs` — todos contra diretórios reais criados em `Path.GetTempPath()` (sem mocks de sistema de arquivos): poda por threshold, agregação recursiva de tamanho/contagem, agregação de extensões através de poda, atributo oculto, acesso negado (via ACL real do Windows, com fallback gracioso caso o ambiente não permita manipular ACL), geração de JSON, e um teste de carga (40 pastas com subpastas aninhadas). 7/7 testes passando.
  - Adicionado o pacote `System.IO.FileSystem.AccessControl` ao projeto de testes (só ali — a produção não depende disso, usa apenas `try/catch` padrão do .NET).
  - Suprimido o warning `CA1416` (API Windows-only) no `.csproj` de testes, já que o projeto tem Windows como plataforma alvo definida (seção 2).
- **Validação manual contra diretório real grande** (fora da suíte automatizada, via execução temporária no `MonitorMemoria.Cli` depois revertida): varredura de `C:\Program Files` — **44.135 arquivos, ~17,7GB, 453 nós na árvore final (pós-poda), 5 pastas marcadas como acesso negado, tempo total: 600ms**. JSON de saída inspecionado manualmente e validado como bem formado.
- **Próximo passo:** iniciar Fase 2 — Pré-filtro heurístico (leitura do `config/heuristics.json`, matching por nome de pasta e por caminho) no projeto `MonitorMemoria.Heuristica`.

### Sessão 4 — Fase 2: Pré-filtro heurístico
- **Novo modelo compartilhado** em `MonitorMemoria.Core.Models`: enum `Classificacao` (`Util`/`LixoProvavel`/`Ambiguo`), com `ClassificacaoJsonConverter` para (de)serializar nos valores em snake_case do vault (`util`/`lixo_provavel`/`ambiguo`). Colocado em Core (não em Heuristica) porque é conceito de domínio compartilhado — a seção 3.3 (veredito da IA) e a 3.5 (schema SQLite) também usam essa mesma classificação.
- **Implementado em `src/MonitorMemoria.Heuristica/`**:
  - `TipoRegra` (enum `NomePasta`/`Caminho`) + conversor JSON para os valores `nome_pasta`/`caminho`.
  - `RegraHeuristica` e `ConjuntoHeuristicas` — modelos de deserialização do `heuristics.json`.
  - `LeitorHeuristicas.CarregarDeArquivo(caminho)` / `CarregarDeJson(json)` — parsing via `System.Text.Json`.
  - `PreFiltroHeuristico.Classificar(caminhoPasta)` — retorna `ResultadoPreFiltro?` (classificação + motivo + padrão que bateu) ou `null` se nenhuma regra bater (significa "segue para IA"). Primeira regra que bate, na ordem do arquivo, vence.
- **Decisões de implementação tomadas nesta sessão** (detalhes não especificados literalmente no vault, mas dentro do escopo já definido da Fase 2):
  - **Matching de `tipo: nome_pasta`**: compara só o último segmento do caminho, case-insensitive.
  - **Matching de `tipo: caminho`**: caminho e padrão são normalizados em segmentos (`\` e `/` tratados como equivalentes) e comparados **segmento a segmento, contíguos e na ordem** — não é uma checagem ingênua de substring. Isso faz o padrão casar tanto com a pasta-alvo quanto com todas as suas descendentes (ex.: `AppData/Local/Temp` casa com `...\AppData\Local\Temp\xyz\arquivo`), mas evita falso positivo tipo `Temp` casando com uma pasta chamada `Temporary` (testado explicitamente).
  - Regras sem NENHUM match retornam `null` — cabe ao chamador (Orquestrador, na Fase 5) decidir mandar para a IA.
- **Testes** em `tests/MonitorMemoria.Tests/PreFiltroHeuristicoTests.cs` (8 novos, 15/15 no total da suíte): carregamento do `heuristics.json` real do repositório, match por nome de pasta case-insensitive, match por caminho (pasta-alvo e descendente), rejeição de falso positivo por prefixo parcial de segmento, retorno `null` quando nada bate, prioridade da primeira regra em caso de conflito, e classificação de `.git` como `util`.
- **Validação de cobertura contra árvore de desenvolvimento real** (`D:\GO Dev` — pasta com projetos reais do usuário: Next.js, Prisma, apps Node, etc. — via execução temporária no `MonitorMemoria.Cli`, depois revertida):
  - 108 pastas na árvore pós-threshold de 5MB → **apenas 5 (4,6%) resolvidas só pela heurística**; 95,4% precisariam ir para a IA.
  - Regras que bateram: `node_modules` (4x, classificado `lixo_provavel`) e `.git` (1x, classificado `util`).
  - **Gap real encontrado**: essa árvore de dev não tem projetos .NET (então `bin`/`obj` nunca bateram), e tem uma pasta `.next` (cache de build do Next.js) que **não existe nenhuma regra para ela** em `config/heuristics.json` — foi parar no "manda para IA" quando poderia ser resolvida de graça pela heurística. Não adicionei essa regra por conta própria nesta sessão, porque o conteúdo do `heuristics.json` é conhecimento de domínio/decisão de produto (seção 2 do vault) e a tarefa desta sessão era medir cobertura, não expandir o conjunto de regras — **sinalizando aqui para o usuário decidir** se quer adicionar regras como `.next`, `dist`, `build`, `.turbo`, `coverage` etc. na próxima sessão ou quando for conveniente.
- **Nenhuma decisão da seção 6 (Pontos em aberto) foi tomada nesta sessão** — Fase 2 não exigiu nenhuma delas.
- **Próximo passo:** iniciar Fase 3 — Motor de julgamento com Ollama (testar modelos, cliente HTTP, prompt estruturado, parsing robusto) no projeto `MonitorMemoria.IA`. Antes de começar, considerar se o usuário quer expandir `config/heuristics.json` com as regras adicionais identificadas acima (não bloqueia a Fase 3, mas reduziria carga de IA).

### Sessão 5 — Fase 3: Motor de julgamento com Ollama
- **Modelos baixados** (ambos permanecem instalados em `D:\Ollama\models`, ~4-5GB cada): `llama3.1:8b` (Q4_K_M) e `mistral:latest` (7.2B, Q4_K_M).
- **Implementado em `src/MonitorMemoria.IA/`**:
  - `FichaPasta` — projeção enxuta de `NodoPasta` para o prompt (própria pasta apenas: tamanho, contagem de arquivos, contagem de subpastas diretas, extensões predominantes, datas, atributos). Nunca inclui conteúdo de arquivo nem a subárvore completa — só agregados, reforçando a regra da seção 2.
  - `ConstrutorPrompt.Montar(ficha)` — monta o prompt em português, instrução explícita para responder só com o JSON `{"categoria", "confianca", "justificativa"}`, sem texto/markdown ao redor.
  - `ClienteOllama` — cliente HTTP para `/api/generate` (`format: "json"`, `stream: false`); construtor aceita `HttpClient` externo (usado nos testes com handler falso) ou cria um próprio apontando para `http://localhost:11434`.
  - `ParserVeredicto.Interpretar(respostaBruta)` — parsing defensivo: extrai o primeiro objeto `{...}` do texto (tolera prosa e blocos ```json ao redor), desserializa, valida a categoria contra os 3 valores conhecidos (com variantes acentuadas), limita confiança a `[0,1]`. Qualquer falha em qualquer etapa (JSON malformado, categoria desconhecida, resposta vazia) cai em `Classificacao.Ambiguo` com uma justificativa explicando o motivo da falha — nunca lança exceção para quem chama.
  - `MotorJulgamentoIA.JulgarAsync(ficha)` — orquestra prompt → chamada HTTP → parsing; erros de rede/timeout também caem em `Ambiguo` (não derrubam a pipeline), reaproveitando o mesmo princípio de resiliência da Fase 1 (erro isolado, execução geral continua).
- **Comparação real Llama 3.1 8B x Mistral** — rodada contra um lote de 8 pastas reais de `D:\GO Dev` (as que sobraram depois do pré-filtro heurístico da Fase 2, ou seja, o lote real que iria para a IA no pipeline de produção), via execução temporária no `MonitorMemoria.Cli` (depois revertida):
  - **Latência**: Llama teve uma primeira chamada de ~52,7s (carga inicial do modelo na memória) e depois 1,2–1,7s por chamada; Mistral ficou consistente em 1,3–5,9s, sem esse pico de cold-start tão extremo. Em regime (excluindo o cold-start), as latências por chamada são comparáveis entre os dois modelos.
  - **Qualidade — achado decisivo**: o Llama classificou como `lixo_provavel` a própria raiz `D:\GO Dev` e dois projetos reais ativos do usuário (`ERP - Enxoval`, `Radar para prospecção`) — pastas de trabalho genuinamente úteis, não lixo. O Mistral acertou essas três como `util`/`ambiguo` (nunca como lixo). Em contrapartida, o Mistral foi mais conservador demais em subpastas de `node_modules` (`ambiguo` ou até `util` onde deveria ser `lixo_provavel` com mais confiança), enquanto o Llama acertou essas com confiança.
  - **Achado adicional sobre confiança**: o Llama retornou `confianca: 0.00` em vários vereditos não-ambíguos (categoria `lixo_provavel`/`util` com justificativa coerente, mas confiança zerada) — sinal de que o campo de confiança do Llama não é bem calibrado nesta tarefa. O Mistral também zerou a confiança uma vez, mas na maioria das respostas o valor foi coerente com a categoria.
  - **Achado arquitetural para a Fase 5**: como o pré-filtro heurístico (Fase 2) classifica cada pasta de forma independente (sem herdar a classificação do pai), subpastas de um `node_modules` já resolvido como `lixo_provavel` (ex.: `node_modules/@prisma`, `node_modules/@next/...`) continuam sendo enviadas à IA individualmente, porque a regra `nome_pasta` só compara o último segmento do caminho. **Sinalizando para o Orquestrador (Fase 5) avaliar**: se a pasta pai já foi classificada como `lixo_provavel` pela heurística, os descendentes deveriam herdar a classificação em vez de gerar uma chamada de IA por subpasta — evita desperdício de chamadas e evita vereditos inconsistentes como os observados no Mistral/Llama para pastas dentro de dependências já descartadas.
  - **Decisão final: usar `mistral` como modelo padrão.** Motivo: o pior tipo de erro para este produto é a IA dizer a um usuário que uma pasta de projeto real e ativa é "lixo provável" — isso mina a confiança no software e pode levar a exclusões erradas mesmo com confirmação manual. O Mistral nunca cometeu esse erro no lote testado; o Llama cometeu em 3 das 8 pastas, incluindo a raiz do workspace de desenvolvimento do próprio usuário. O excesso de cautela do Mistral (retornar `ambiguo` em vez de `lixo_provavel` com confiança) é um erro muito mais seguro, já que cai no modo interativo (pergunta ao usuário) em vez de arriscar um relatório equivocado. Latência não foi fator decisivo — ambos ficam na casa de 1-6s por pasta em regime, adequado para uso interativo. `llama3.1:8b` permanece instalado como alternativa configurável, caso o usuário queira testar outro perfil de custo/qualidade no futuro.
- **Testes** (30/30 no total da suíte, 8 novos + 2 de integração real):
  - `ParserVeredictoTests` (8 testes): JSON válido, JSON com prosa/markdown ao redor, JSON malformado, resposta sem JSON, categoria desconhecida, resposta vazia, confiança fora de `[0,1]`, justificativa ausente.
  - `ConstrutorPromptTests` (3 testes): inclusão de metadados no prompt, instrução de formato JSON, tratamento de datas ausentes.
  - `ClienteOllamaTests` (2 testes): request HTTP correta (`/api/generate`, corpo com `model`/`prompt`/`format`/`stream`) via `HttpMessageHandler` falso, e propagação de erro HTTP.
  - `MotorJulgamentoIAIntegracaoTests` (2 testes, **reais, sem mock** — chamam o Mistral de verdade rodando nesta máquina): valida que o motor sempre retorna um veredito estruturado válido para uma pasta de dependências e para uma pasta genérica de documentos. Pulam graciosamente (sem falhar a suíte) se o Ollama não estiver acessível, seguindo o mesmo padrão de skip gracioso já usado no teste de ACL da Fase 1.
- **Nenhuma outra decisão da seção 6 foi tomada nesta sessão** além da escolha do modelo (que já estava marcada para decidir aqui).
- **Próximo passo:** iniciar Fase 4 — Persistência (SQLite) no projeto `MonitorMemoria.Dados`: decidir EF Core vs Dapper (ponto em aberto da seção 6), criar o schema da seção 3.5, gravação de `pastas_revisadas`/`preferencias_usuario`/`execucoes`. Ao chegar na Fase 5 (Orquestrador), revisitar o achado sobre herança de classificação heurística em subpastas de pastas já resolvidas (ver acima).

### Sessão 6 — Fase 4: Persistência (SQLite)
- **Decisão: Dapper (não EF Core).** Motivo: o schema é pequeno (3 tabelas, sem relacionamentos complexos), o app é desktop single-user sem concorrência multi-processo, e as consultas necessárias são inserções simples + leituras diretas — o EF Core traria change tracking, migrations e uma abstração LINQ que não têm uso real aqui, só overhead conceitual e de inicialização. Dapper mapeia objetos a partir de SQL explícito, o que combina com a filosofia do projeto de manter peças simples e explícitas (mesmo raciocínio por trás de escolher SQLite sem servidor e `heuristics.json` como texto plano editável). Pacotes adicionados ao projeto `MonitorMemoria.Dados`: `Dapper` e `Microsoft.Data.Sqlite`.
- **Refactor prévio no Core** (necessário para não duplicar lógica entre Heuristica e Dados, já que "preferências do usuário" usa exatamente a mesma semântica de regra `nome_pasta`/`caminho` que `heuristics.json`):
  - `TipoRegra` (antes em `MonitorMemoria.Heuristica`) e seu conversor JSON foram movidos para `MonitorMemoria.Core.Regras`.
  - Extraído `CasadorDePadrao.Corresponde(caminho, tipo, padrao)` para `MonitorMemoria.Core.Regras` — a lógica de matching segmento-a-segmento que antes vivia privada dentro de `PreFiltroHeuristico` (Fase 2), agora compartilhada.
  - Adicionado `ClassificacaoTexto` (`Core.Models`) e `TipoRegraTexto` (`Core.Regras`) — conversão texto↔enum reutilizada tanto pelos conversores JSON quanto pelas colunas TEXT do SQLite, evitando duas tabelas de mapeamento divergentes para o mesmo enum.
  - `PreFiltroHeuristico` (Heuristica) foi simplificado para usar `CasadorDePadrao` em vez de sua própria cópia da lógica. Suíte de testes da Fase 2 continua 100% passando após o refactor (validado antes de prosseguir).
- **Schema criado em `src/MonitorMemoria.Dados/Esquema.cs`** — refinamento documentado da seção 3.5 (`CREATE TABLE IF NOT EXISTS`, aplicado automaticamente ao abrir a conexão):
  - `pastas_revisadas`: igual ao vault, sem mudanças.
  - `preferencias_usuario`: **adicionada coluna `tipo`** (`nome_pasta`/`caminho`) — sem ela seria impossível aplicar a preferência com a mesma semântica de matching das regras heurísticas (o vault original só tinha `padrao` + `classificacao_forcada`, faltava dizer *como* casar o padrão). **Adicionado `UNIQUE(padrao, tipo)` + coluna `atualizado_em`** — preferência agora é upsert (uma única linha por padrão/tipo) em vez de acumular linhas potencialmente contraditórias se o usuário forçar a mesma pasta duas vezes.
  - `execucoes`: igual ao vault, com `espaco_recuperado_mb` explicitamente `DEFAULT 0` (documentado que fica sempre 0 até a Fase 6 implementar exclusão de verdade).
  - **`origem_decisao` (em `pastas_revisadas`) passa a aceitar também `'preferencia'`**, além dos três valores originais do vault (`heuristica`/`ia`/`usuario`) — necessário porque a seção 3.4 trata "preferências salvas" como uma etapa própria do pipeline, distinta da heurística; gravar uma decisão de preferência como se fosse heurística ou usuário seria enganoso no relatório.
- **Implementado em `src/MonitorMemoria.Dados/`**:
  - `ConexaoSqlite` — abre conexões (`Microsoft.Data.Sqlite`), cria o arquivo/pasta se não existir, garante o schema no construtor, expõe `CaminhoPadrao` (`%LOCALAPPDATA%\MonitorMemoria\dados.db`, convenção padrão de app Windows) como sugestão de local — quem instancia pode passar qualquer caminho. Configura `Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true` uma vez (mapeia `classificacao_final` ↔ `ClassificacaoFinal` sem exigir alias em cada SELECT).
  - `RepositorioPastasRevisadas` — `RegistrarAsync`/`RegistrarLoteAsync` (grava o lote inteiro de uma execução) e `ListarTodasAsync`.
  - `RepositorioPreferenciasUsuario` — `SalvarAsync` (upsert via `ON CONFLICT(padrao, tipo) DO UPDATE`) e `ListarTodasAsync`.
  - `RepositorioExecucoes` — `RegistrarAsync`/`ListarTodasAsync`.
  - `AplicadorPreferencias.Classificar(caminho)` — espelha a forma do `PreFiltroHeuristico` da Fase 2 (retorna `ResultadoPreferencia?`, `null` = nenhuma preferência bate), mas fonte é `preferencias_usuario` em vez do `heuristics.json`. Quando padrões *diferentes* combinam com o mesmo caminho, a preferência mais recentemente atualizada (`atualizado_em DESC`) vence — só é relevante nesse caso, já que o upsert já garante uma única linha por padrão/tipo idêntico.
  - `OrigemDecisao` (enum + conversão texto), `PastaRevisada`, `PreferenciaUsuario`, `Execucao`, `ResultadoPreferencia` — modelos de domínio da camada.
- **Testes** (40/40 no total da suíte, 10 novos, todos contra um arquivo SQLite real em `Path.GetTempPath()`, sem mocks): gravação/leitura de pasta revisada, gravação em lote, persistência sobrevivendo a uma nova instância de `ConexaoSqlite` no mesmo arquivo (simula reabrir o programa), salvar/listar preferência, upsert substituindo classificação anterior em vez de duplicar, preferência tendo prioridade sobre o que a heurística diria (`node_modules` forçado como `util`), retorno `null` sem preferência, desempate por preferência mais recente quando dois padrões diferentes batem no mesmo caminho, registro/listagem de execuções, ordenação por data.
- **Nenhuma outra decisão da seção 6 foi tomada nesta sessão** além da escolha do ORM (que já estava marcada para decidir aqui).
- **Próximo passo:** iniciar Fase 5 — Orquestrador no projeto `MonitorMemoria.Orquestrador`: pipeline completa `scanner → heurística → preferências salvas → IA → decisão`, modos relatório/interativo, gravação de respostas do modo interativo como novas `preferencias_usuario`. **Lembrar de revisitar dois achados de sessões anteriores** ao montar o Orquestrador: (1) herança de classificação heurística em subpastas de pastas já resolvidas (sessão 5); (2) a ordem real do pipeline deve checar `AplicadorPreferencias` **antes** do `PreFiltroHeuristico` (preferências têm prioridade — é literalmente o texto da seção 3.4, e o `AplicadorPreferencias` desta sessão já foi construído para ser chamado nesse ponto).

### Sessão 7 — Fase 5: Orquestrador
- **Ordem real da pipeline implementada**: `scanner → preferências salvas → pré-filtro heurístico → IA → decisão`. A seção 3.4 tem um texto solto que lista "heurística → preferências", mas a instrução explícita da Fase 4 ("aplicação de preferencias_usuario ANTES do pré-filtro heurístico") é a que vale — resolvido e documentado explicitamente no cabeçalho de `Orquestrador.cs` para não se perder de novo.
- **Resolvido o achado da sessão 5 (subpastas de pasta já resolvida gerando chamada de IA à toa)** com uma regra geral, não só para `node_modules`: **uma pasta resolvida por preferência OU heurística nunca tem suas subpastas recursivamente reclassificadas** — a regra que bateu é entendida como caracterizando a subárvore inteira (ex.: tudo dentro de um `node_modules` já resolvido herda o veredito, sem gastar IA pasta por pasta). Já **um veredito vindo da IA não implica homogeneidade da subárvore** (o julgamento é só sobre os metadados agregados daquela pasta específica) — a recursão continua normalmente após um veredito de IA, mesmo quando `ambiguo`. Testado explicitamente (`Pasta_resolvida_por_heuristica_nao_recorre_para_subpastas`, `Veredito_de_ia_nao_ambiguo_continua_recorrendo_para_subpastas`).
- **Decisão de design não pedida explicitamente no vault, mas necessária para implementar**: quando o modo interativo resolve uma pasta `ambigua` (de qualquer origem — heurística, preferência ou IA), essa é uma decisão deliberada do usuário e por isso também **não recorre** para subpastas (mesma lógica de "a decisão cobre a subárvore inteira"). A nova preferência salva a partir dessa decisão usa **`tipo: caminho` com o caminho completo da pasta exata perguntada** — não `nome_pasta` — para não generalizar demais a partir de uma única resposta pontual (ex.: o usuário decidir sobre uma pasta `cache` específica não deveria forçar toda pasta chamada `cache` no disco inteiro a herdar essa resposta).
- **Pastas com `AcessoNegado` (Fase 1) nunca entram na pipeline de classificação** — não são checadas contra preferência/heurística/IA, e não geram linha em `pastas_revisadas` (não há o que persistir; é diferente de um veredito genuíno de `ambiguo`). Aparecem no relatório com uma flag própria (`ItemRelatorio.AcessoNegado = true`, `Classificacao` e `Origem` nulos) em vez de serem forçadas a caber em uma das 3 classificações.
- **Refactor de DRY**: a lógica de negar/liberar ACL (usada em testes desde a Fase 1) foi extraída de `VarredorDiretoriosTests` para `AcessoNegadoHelper.cs` compartilhado, já que a Fase 5 precisava do mesmo mecanismo para testar pasta com acesso negado no Orquestrador.
- **Implementado em `src/MonitorMemoria.Orquestrador/`**:
  - `ModoExecucao` (enum `Relatorio`/`Interativo`) e `OpcoesOrquestrador` (config para alternar — item 5 da Fase 5).
  - `IInterlocutorUsuario` — abstração para "perguntar ao usuário" (`PerguntarAsync(pasta, justificativa) -> Task<Classificacao>`). O Orquestrador não conhece CLI nem console (seção 2: "engine deve expor interface limpa, sem acoplar UI ao core") — a Fase 7 (CLI provisória) e a futura UI (Fase 8) implementam essa interface do jeito que for melhor pra cada uma. Só é exigida (lança `ArgumentException` se nula) quando `Modo = Interativo`.
  - `ItemRelatorio` / `RelatorioFinal` — saída agregada, ordenada por `TamanhoBytes` decrescente; `EspacoRecuperavelMb` = soma dos itens `LixoProvavel`.
  - `Orquestrador` — classe principal, recebe todas as dependências prontas via construtor (scanner, pré-filtro heurístico, os 3 repositórios do Dados, motor de IA) e expõe `ExecutarAsync(caminhoRaiz, opcoes, interlocutor?, ct)`. Ao final de cada execução, grava o lote inteiro em `pastas_revisadas` e registra uma linha em `execucoes` com as métricas agregadas.
  - Pequeno acréscimo em `MonitorMemoria.Dados.AplicadorPreferencias` (Fase 4): método `Adicionar(PreferenciaUsuario)` — aplica uma preferência recém-salva imediatamente em memória, sem esperar reler o banco, para que uma decisão do modo interativo valha para o resto da MESMA execução (não só em execuções futuras).
- **Testes** (50/50 no total da suíte, 10 novos): `OrquestradorTests.cs` usa um `MotorJulgamentoIA` fake (`FakeIA.cs`, com `HttpMessageHandler` falso que extrai o caminho exato da linha "- Caminho: X" do prompt — **não** por `Contains` simples, porque o caminho da raiz é literalmente um prefixo do caminho dos filhos e uma checagem por substring casaria errado; resposta padrão "util" para qualquer caminho não configurado explicitamente, pra não exigir que cada teste enumere toda pasta intermediária da árvore) e um `InterlocutorFalso` (`IInterlocutorUsuario` fake). Cobrem: pasta resolvida por heurística não recorre, preferência tem prioridade sobre heurística, veredito de IA não-ambíguo continua recorrendo, modo relatório registra ambíguo sem perguntar (e sem interlocutor), modo interativo sem interlocutor lança exceção, modo interativo pergunta e grava como preferência (com caminho completo, `tipo: caminho`), decisão interativa não recorre, gravação em lote + métricas de execução, pasta com acesso negado não entra na pipeline nem é persistida.
  - **+ 1 teste de integração real** (`OrquestradorIntegracaoRealTests.cs`, sem nenhum fake: scanner real, `heuristics.json` real do repositório, SQLite real, Mistral rodando de verdade) — roda a pipeline completa em modo relatório contra uma árvore real com `node_modules` (resolvido pela heurística) e uma pasta `src` genérica (resolvida pela IA de verdade). Pulei graciosamente se o Ollama não estiver acessível, mesmo padrão das Fases 1 e 3.
  - **Achado durante a escrita do teste real**: a pasta temporária de teste (`Path.GetTempPath()`) fica dentro de `AppData\Local\Temp`, e o `heuristics.json` real tem justamente uma regra de caminho para `AppData/Local/Temp` — então a PRÓPRIA raiz do teste seria classificada como `lixo_provavel` pela heurística antes de sequer chegar em `MeuProjeto` (comportamento correto da pipeline, só que incompatível com o cenário do teste). Corrigido usando `%USERPROFILE%` como base do diretório de teste em vez de `%TEMP%`, especificamente nesse teste de integração real (os testes unitários com heurística controlada em memória não têm esse problema, porque a lista de regras deles não inclui a regra de Temp).
- **Nenhuma decisão da seção 6 foi resolvida nesta sessão** — a estratégia de cache por `LastWriteTime` (que poderia ter sido decidida na Fase 3 ou na Fase 5) continua em aberto; não bloqueou a implementação, fica anotado na seção 6 como pendência ainda não resolvida.
- **Próximo passo:** iniciar Fase 6 — Ação de exclusão: gerar lista de candidatos ordenada por espaço recuperável (o `RelatorioFinal` já vem ordenado, é só filtrar por `LixoProvavel`), confirmação explícita obrigatória, decidir se implementa quarentena temporária antes da exclusão definitiva (ponto em aberto da seção 6), e implementar a exclusão/movimentação com logging.

### Sessão 8 — Fase 6: Ação de exclusão
- **Decisão: quarentena, não exclusão direta.** Motivo: mesmo com confirmação explícita do usuário, o risco de perda de dado real não desaparece — a Fase 3 já mostrou concretamente que a IA (Llama) pode classificar erroneamente uma pasta de projeto ativo como `lixo_provavel`, e um erro humano na hora de confirmar (clicar no item errado, confirmar em lote sem revisar linha a linha) é sempre possível. Mover para quarentena em vez de apagar de verdade dá uma janela de recuperação sem custo perceptível — como a quarentena fica na MESMA unidade do item original, a movimentação é `Directory.Move` (renomeação atômica de metadados), não uma cópia+exclusão, então não há penalidade de performance nem para pastas de dezenas de GB. Isso também é consistente com o tom do produto inteiro (seção 1: "traz contexto e justificativa", não é uma ferramenta que age às cegas) e com a mitigação já sugerida na seção 7 do vault. Não implementei (por não ter sido pedido nesta sessão, e para não expandir escopo): comando de restaurar um item da quarentena, ou de esvaziá-la definitivamente — ambos ficam como próximo passo natural.
- **Onde a lógica mora**: não foi criado um projeto novo — o diagrama da seção 3 já mostra "Ação de exclusão" como continuação direta do Orquestrador ("Relatório final / Ação de exclusão" no mesmo estágio final), então a implementação ficou em `src/MonitorMemoria.Orquestrador/Exclusao/` (subpasta nova dentro do projeto já existente), com o log persistido em `MonitorMemoria.Dados` (mesma casa dos outros repositórios).
- **Schema refinado**: nova tabela `itens_quarentena` (`caminho_original`, `caminho_quarentena` nullable, `tamanho_bytes`, `justificativa`, `data_movimentacao`, `sucesso`, `erro` nullable) — registra TODA tentativa de exclusão, sucesso ou falha, não só as bem-sucedidas; isso é o "logging da ação" pedido no item 4. `execucoes.espaco_recuperado_mb` **continua sempre 0** — é escrito pelo Orquestrador (Fase 5) no momento do scan, antes de qualquer decisão de exclusão acontecer (a confirmação do usuário é sempre um passo posterior e separado); o espaço de fato recuperado agora vive no log de `itens_quarentena` (soma de `tamanho_bytes` dos itens com `sucesso=1`). Reconciliar/atualizar retroativamente o `espaco_recuperado_mb` de uma execução específica é um refinamento futuro razoável, não pedido nesta sessão.
- **Implementado em `src/MonitorMemoria.Orquestrador/Exclusao/`**:
  - `CandidatoExclusao` — pasta `lixo_provavel` candidata (caminho, tamanho, justificativa).
  - `GeradorCandidatosExclusao.Gerar(relatorio)` — item 1 da Fase 6: filtra só `LixoProvavel` do `RelatorioFinal` e ordena por `TamanhoBytes` decrescente (o relatório já vem ordenado da Fase 5, mas a função reordena de forma defensiva, independente da garantia do chamador).
  - `ResultadoExclusao` — sucesso/falha + caminho na quarentena ou mensagem de erro.
  - `ExecutorExclusao.ExcluirAsync(candidatos, caminhosConfirmados)` — item 2 (confirmação explícita) é estrutural, não um booleano: **nada é movido a menos que o caminho apareça literalmente no conjunto `caminhosConfirmados`** passado pelo chamador — não existe um "confirmar tudo" implícito. Move cada candidato confirmado via `Directory.Move` para `{unidade}:\$MonitorMemoria.Quarentena\{timestamp-com-milissegundos}_{guid-curto}_{nomeOriginal}` (o sufixo de guid evita colisão quando duas pastas de mesmo nome — ex.: dois `node_modules` de projetos diferentes — são movidas no mesmo lote), cria/marca a raiz da quarentena como oculta, e loga cada tentativa (sucesso ou falha) via `RepositorioItensQuarentena`. Falha em um item (ex.: pasta que sumiu entre o relatório e a confirmação) não derruba o restante do lote — mesmo princípio de resiliência das Fases 1, 3 e 5.
- **Implementado em `src/MonitorMemoria.Dados/`**: `ItemQuarentena` (modelo) e `RepositorioItensQuarentena` (`RegistrarAsync`/`ListarTodosAsync`).
- **Testes** (58/58 no total da suíte, 8 novos, todos contra pastas e SQLite reais, sem mocks — `Directory.Move` de verdade): `GeradorCandidatosExclusaoTests` (filtra só lixo_provável, ordena por tamanho decrescente, ignora pasta com acesso negado) e `ExecutorExclusaoTests` (só move o que está na lista de confirmados — a pasta não confirmada continua no lugar original; move pra quarentena na mesma unidade com conteúdo íntegro e marca a raiz como oculta; registra sucesso em `itens_quarentena`; registra falha de um item inexistente sem impedir que o próximo item do lote seja processado normalmente; duas pastas de mesmo nome (`node_modules` de dois projetos) não colidem no destino da quarentena).
- **Nenhuma outra decisão da seção 6 foi resolvida nesta sessão** além da quarentena (que já estava marcada para decidir aqui) — a estratégia de cache por `LastWriteTime` continua em aberto.
- **Próximo passo:** iniciar Fase 7 — Interface CLI provisória no projeto `MonitorMemoria.Cli`: comandos `scan <caminho>`, `--modo=relatorio|interativo`, `--config=heuristics.json`; exibir relatório formatado no terminal; implementar concretamente o `IInterlocutorUsuario` (Fase 5) via console para o modo interativo funcionar de ponta a ponta pela primeira vez fora de testes; oferecer um jeito de listar candidatos a exclusão e confirmar (usando `GeradorCandidatosExclusao`/`ExecutorExclusao` desta sessão) via terminal; validar o fluxo completo manualmente contra uma pasta real.

### Sessão 9 — Fase 7: Interface CLI provisória
- **Parsing de argumentos manual** (`AnalisadorArgumentos.cs`), sem biblioteca externa (ex.: System.CommandLine) — consistente com a filosofia de peças simples e explícitas do projeto (mesmo raciocínio das Fases 4 e 6). Sintaxe: `scan <caminho> [--modo=relatorio|interativo] [--config=<heuristics.json>]`. `--config` default é `config/heuristics.json` relativo ao diretório de trabalho atual (`Environment.CurrentDirectory`) — funciona quando o usuário roda `dotnet run --project src/MonitorMemoria.Cli -- scan ...` a partir da raiz do repositório (validado: `dotnet run` preserva o cwd do shell que o invocou, não usa o diretório do `.csproj`).
- **Refactor DRY**: `FormatarTamanho` (antes privado em `ConstrutorPrompt.cs`, Fase 3) foi extraído para `MonitorMemoria.Core.FormatadorTamanho` — a CLI precisava exatamente da mesma formatação para exibir o relatório, então virou a terceira reaproveitação da mesma lógica (mesmo padrão que motivou extrair `CasadorDePadrao` na Fase 4).
- **Implementado em `src/MonitorMemoria.Cli/`**:
  - `InterlocutorConsole` — primeira implementação real (fora de testes) de `IInterlocutorUsuario` (Fase 5): mostra caminho/tamanho/motivo da ambiguidade e pergunta `[u]til`/`[l]ixo provável`/`[a]mbíguo`, repetindo até uma resposta válida.
  - `ImpressorRelatorio.Exibir` — imprime tempo de execução, total de pastas, espaço recuperável, e cada item com rótulo de classificação (ou `[ACESSO NEGADO]` para pastas não analisadas), tamanho formatado e origem+justificativa.
  - `Program.cs` — fluxo completo: parse → valida caminho/config existem → monta todas as dependências (scanner, heurística do arquivo indicado, os 3 repositórios do Dados sobre `ConexaoSqlite.CaminhoPadrao`, `MotorJulgamentoIA` com `mistral` via `ClienteOllama` padrão) → roda `Orquestrador.ExecutarAsync` → imprime relatório → **se houver candidatos a exclusão, lista numerada e pergunta quais mover para quarentena** (`GeradorCandidatosExclusao` + `ExecutorExclusao` da Fase 6), imprime sucesso/falha de cada um.
- **Achado real durante a validação manual (item 3 da Fase 7) — corrigido nesta sessão**: rodando o modo interativo contra `D:\GO Dev\ERP - Enxoval` de verdade, o Mistral respondeu `"categoria": "ambigua"` (concordância gramatical no feminino com a palavra "categoria", em vez de "ambiguo") — o `ParserVeredicto` (Fase 3) não reconhecia essa variante e caía no fallback de "categoria desconhecida", perdendo a justificativa real do modelo (o usuário via uma mensagem de erro do parser em vez do motivo de verdade). **Corrigido**: `InterpretarCategoria` agora aceita `"ambigua"`/`"ambígua"` além de `"ambiguo"`/`"ambíguo"`. Teste novo (`Deve_aceitar_variante_feminina_ambigua`) e revalidado manualmente — a segunda rodada mostrou a justificativa real do modelo corretamente.
- **Validação ponta a ponta manual, tudo real** (Ollama/Mistral rodando, SQLite em `%LOCALAPPDATA%\MonitorMemoria\dados.db`, sem mocks):
  - **Modo relatório** contra `D:\GO Dev\ERP - Enxoval\apps\api`: `node_modules` resolvido pela heurística (sem recursão, como esperado da Fase 5) classificado `lixo_provavel`; a pasta `api` julgada `util` pela IA de verdade; listagem de 1 candidato a exclusão exibida corretamente.
  - **Modo interativo** contra `D:\GO Dev\ERP - Enxoval` (a raiz inteira, ~808MB): IA retornou `ambíguo`; respondi `u` (útil) — virou preferência (`tipo: caminho`, `Usuario`), relatório final mostrou a decisão corretamente.
  - **Reexecutado o mesmo comando** logo em seguida: a pasta foi resolvida em 0,2s com origem `Preferencia` — confirma que o aprendizado incremental entre execuções (seção 3.4: "Respostas do modo interativo alimentam o SQLite") funciona de ponta a ponta pela primeira vez fora de testes.
  - **Modo interativo** contra `D:\GO Dev\Radar para prospecção` (pasta ainda não vista): IA `ambíguo` de novo, com justificativa real (confirma o fix do "ambigua"); respondi `a` (deixar ambíguo) desta vez.
  - **Fluxo de exclusão completo** validado contra uma pasta descartável criada só para o teste (`node_modules` sintético de 5,7MB em `Desktop\teste_exclusao_cli`, apagada ao final): relatório listou o candidato, respondi `1`, a pasta foi realmente movida via `Directory.Move` para `C:\$MonitorMemoria.Quarentena\...` com o conteúdo íntegro — confirmado no disco antes de limpar.
- **Achado/inconsistência sinalizada, não corrigida nesta sessão** (fora do escopo de "implementar a CLI", envolveria mudar o comportamento já testado do Orquestrador na Fase 5): o prompt do `InterlocutorConsole` rotula a opção `a` como **"ambíguo (deixar pendente)"**, mas o `Orquestrador` trata QUALQUER resposta interativa — inclusive escolher continuar ambíguo — como uma "decisão deliberada do usuário" que gera uma `preferencia_usuario` permanente (`tipo: caminho`, `Usuario`) e nunca mais pergunta de novo sobre aquela pasta exata. Ou seja, "deixar pendente" na prática não fica pendente — fica travado como ambíguo para sempre. Isso pode não ser o comportamento desejado (parece mais razoável que só `u`/`l` gerem preferência, e `a` realmente pule sem salvar nada, voltando a perguntar na próxima execução). **Sinalizando para o usuário decidir** se quer esse ajuste — envolve reabrir `Orquestrador.cs` (Fase 5) e seus testes.
- **Nota sobre o banco real**: como a CLI usa `ConexaoSqlite.CaminhoPadrao` (`%LOCALAPPDATA%\MonitorMemoria\dados.db`, o local de produção de verdade, não um arquivo de teste), as validações manuais desta sessão gravaram dados reais nele: uma preferência (`D:\GO Dev\ERP - Enxoval` → `util`), várias linhas em `pastas_revisadas`/`execucoes`, e uma linha de sucesso em `itens_quarentena` (do teste do fluxo de exclusão). Não apaguei nem resetei esse banco — é uma ação destrutiva que não foi pedida. Se o usuário quiser começar com um banco limpo antes de usar o software de verdade, é só apagar o arquivo (o schema é recriado automaticamente na próxima execução).
- **Testes** (59/59 no total da suíte, 1 novo: `Deve_aceitar_variante_feminina_ambigua`). A CLI em si não ganhou testes automatizados nesta sessão — é uma composição fina de peças já testadas individualmente (Orquestrador, Exclusão, repositórios), e a validação real pedida no item 3 da Fase 7 foi feita manualmente como está documentado acima, não via suíte automatizada (`Program.cs` de nível superior não é facilmente testável por design; o valor de um teste automatizado aqui seria baixo comparado ao custo).
- **Nenhuma decisão da seção 6 foi resolvida nesta sessão** — a estratégia de cache por `LastWriteTime` continua em aberto; o formato da interface para a UI futura (seção 6, "decidir na Fase 8") também continua para a próxima sessão.
- **Próximo passo:** iniciar Fase 8 — Preparação para a UI (Claude Design): decidir o formato exato da interface que a UI vai consumir (API HTTP local, named pipes, ou biblioteca referenciada diretamente — ponto em aberto da seção 6), expor endpoints/métodos claros (iniciar varredura, consultar progresso, listar candidatos, confirmar exclusão), documentar contratos de dados em `docs/api-contract.md`. Antes ou durante, considerar levar ao usuário a inconsistência do `a` (ambíguo) sinalizada acima.

### Sessão 10 — Fase 8: Preparação para a UI (Claude Design)
- **Decisão: API HTTP local (não named pipes, não biblioteca referenciada diretamente).** Motivo: "Claude Design" — a ferramenta que vai construir a UI — tipicamente produz artefatos web (HTML/JS, possivelmente um app React/Vue ou Electron), não binários .NET. HTTP+JSON é o transporte mais agnóstico de framework: consumível via `fetch()`/`axios` de qualquer stack, sem exigir que a UI seja .NET (o que uma referência de biblioteca direta exigiria — contradiria a própria seção 2 do vault: "engine deve expor interface limpa para não acoplar UI ao core") e sem exigir uma ponte nativa como named pipes exigiriam de um app web/Electron. HTTP local também permite depuração manual trivial (curl, Postman, o próprio browser) durante o desenvolvimento da UI. Servido em `http://127.0.0.1:5179` — **loopback apenas**, nunca exposto na rede (a API move pastas de verdade para quarentena).
- **Novo projeto `MonitorMemoria.Api`** (ASP.NET Core, minimal API, `Microsoft.NET.Sdk.Web`) — adicionado à solution e à seção 4 do vault. Referencia só `MonitorMemoria.Orquestrador` (que já traz `Core`/`Heuristica`/`IA`/`Dados` transitivamente, mesmo padrão da CLI desde a Fase 0).
- **5 endpoints implementados** (item 2 da Fase 8 — os 4 pedidos literalmente, mais 1 necessário para o modo interativo funcionar via HTTP):
  1. `POST /varreduras` — inicia uma varredura em segundo plano (`Task.Run`), devolve um `id` (GUID) imediatamente. Corpo: `{ caminho, modo, configHeuristicas? }`.
  2. `GET /varreduras/{id}` — consulta progresso. Sem progresso percentual granular (o `Orquestrador` da Fase 5 não expõe hook incremental, e adicionar isso não foi pedido nesta sessão) — só 4 estados: `em_andamento`, `aguardando_resposta`, `concluida`, `erro`.
  3. `GET /varreduras/{id}/candidatos` — `GeradorCandidatosExclusao.Gerar` (Fase 6) aplicado ao relatório da varredura concluída.
  4. `POST /varreduras/{id}/exclusoes` — `ExecutorExclusao.ExcluirAsync` (Fase 6); a confirmação explícita continua estrutural (só move o que aparece literalmente no array `caminhos` do corpo).
  5. `POST /varreduras/{id}/respostas` — **não estava nos 4 itens literais da tarefa**, mas é uma consequência necessária: o modo interativo (Fase 5) pausa numa pasta `ambiguo` e espera uma decisão; via HTTP isso vira "consultar estado, ver `perguntaPendente`, responder aqui, consultar de novo".
- **Ponte modo-interativo↔HTTP**: `InterlocutorHttp` (implementa `IInterlocutorUsuario` da Fase 5) usa um `TaskCompletionSource<Classificacao>` — `PerguntarAsync` cria o TCS e retorna sua `Task` (suspendendo a recursão do `Orquestrador` exatamente ali, do mesmo jeito que `Console.ReadLine()` suspendia a CLI na Fase 7), e o endpoint de respostas chama `Responder(classificacao)` que completa o TCS e deixa a varredura retomar sozinha em segundo plano. `RegistroVarredura.EstadoEfetivo` deriva `aguardando_resposta` automaticamente checando se `Interlocutor.PastaPendente != null`, sem precisar sincronizar um campo de estado à parte.
- **Refactors/adições necessárias para os contratos JSON saírem corretos**:
  - `OrigemDecisao` (Dados, Fase 4) ganhou `OrigemDecisaoJsonConverter` — não existia porque até agora esse enum só trafegava como coluna TEXT do SQLite (via `OrigemDecisaoTexto` chamado manualmente pelos repositórios), nunca via `System.Text.Json`. Agora que `ItemRelatorio`/`RelatorioFinal` (que contêm `OrigemDecisao?`) são serializados diretamente como resposta HTTP, precisava de um conversor, seguindo o mesmo padrão de `ClassificacaoJsonConverter`/`TipoRegraJsonConverter`.
  - `ModoExecucaoTexto` (novo, `MonitorMemoria.Orquestrador`) — extraído do parsing manual que já existia dentro de `AnalisadorArgumentos` (CLI, Fase 7); a API precisava exatamente da mesma conversão texto↔`ModoExecucao`, então virou compartilhado (mesmo padrão de extração de `FormatadorTamanho` na Fase 7). A CLI foi atualizada para usar o helper em vez da cópia própria.
  - Enums só da API sem conversor dedicado (`EstadoVarredura`) caem num `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)` configurado globalmente em `Program.cs` — gera `"em_andamento"`, `"aguardando_resposta"` etc., no mesmo estilo dos demais contratos, sem precisar escrever um conversor customizado só para esse enum específico.
  - **`ItemRelatorio`/`RelatorioFinal`/`CandidatoExclusao`/`ResultadoExclusao` (Fases 5 e 6) são serializados diretamente como resposta HTTP, sem uma camada extra de DTOs** — já eram objetos simples e limpos o bastante para servir de contrato também; só os corpos de REQUISIÇÃO (`IniciarVarreduraRequisicao`, `ResponderPerguntaRequisicao`, `ConfirmarExclusaoRequisicao`) e o envelope de status (`StatusVarreduraResposta`, `PerguntaPendenteResposta`) são tipos novos, específicos da API.
- **`docs/api-contract.md` criado** (item 3 da Fase 8) — documenta os 5 endpoints com exemplos de request/response, os 2 fluxos típicos (relatório e interativo) em diagrama de sequência textual, e uma seção explícita de **limitações conhecidas** (sem progresso percentual, sem WebSocket/SSE, estado em memória perdido em restart, sem CRUD de quarentena, CORS aberto).
- **Achado real durante a validação manual**: `Environment.CurrentDirectory` do processo variou dependendo de como foi iniciado — rodando via `dotnet run --project src/MonitorMemoria.Api`, o diretório de trabalho ficou sendo a pasta do PRÓPRIO projeto (`src/MonitorMemoria.Api`), não a raiz do repo como a CLI mostrou ser o caso na Fase 7 (mesma forma de invocar, resultado diferente — não investiguei a fundo por que `dotnet run` se comportou diferente entre os dois projetos, mas o efeito prático foi visível: o `configHeuristicas` default não resolveu para `config/heuristics.json` da raiz). **Documentado como limitação em `docs/api-contract.md`** com a recomendação de a UI sempre enviar `configHeuristicas` como caminho absoluto, em vez de depender do default.
- **Validação ponta a ponta manual, tudo real** (Ollama/Mistral, SQLite em `%LOCALAPPDATA%\MonitorMemoria\dados.db`, API rodando de verdade em `127.0.0.1:5179`, sem mocks):
  - `POST /varreduras` (modo relatório) contra `D:\GO Dev\ERP - Enxoval\apps\web` — resolvido em ~0s via preferência salva na Fase 7 (`origem: "preferencia"`), confirmando que o mecanismo de matching por `tipo: caminho` também alcança subpastas de um caminho preferido (a preferência era sobre `...\ERP - Enxoval`, e `...\ERP - Enxoval\apps\web` também casou — comportamento correto e esperado da Fase 4/5, só nunca tinha sido observado nesse caminho específico antes).
  - `POST /varreduras` (modo relatório) contra uma pasta descartável criada só para o teste, com `node_modules` sintético: `GET /candidatos` → `POST /exclusoes` com o caminho exato devolvido → pasta realmente movida via `Directory.Move` para `C:\$MonitorMemoria.Quarentena\...` — confirmado no disco, depois limpo.
  - `POST /varreduras` (**modo interativo**) contra `D:\GO Dev\2 meses de namoro` (pasta ainda não tocada em sessões anteriores): `GET /varreduras/{id}` mostrou `estado: "aguardando_resposta"` com `perguntaPendente` preenchida corretamente; `POST /respostas` com `{"classificacao":"util"}` → `204` → nova consulta mostrou `estado: "concluida"` com o item resolvido como `origem: "usuario"` — o fluxo interativo completo funcionando via HTTP, ponta a ponta, pela primeira vez.
  - Artefatos de teste (pasta descartável + quarentena) limpos ao final; processo da API encerrado.
- **Nenhuma outra decisão da seção 6 foi resolvida nesta sessão** além do formato da interface (que já estava marcada para decidir aqui) — a estratégia de cache por `LastWriteTime` continua em aberto, e a inconsistência do "ambíguo (deixar pendente)" sinalizada na sessão 9 continua sem resolver (documentada de novo em `docs/api-contract.md`, seção do endpoint de respostas).
- **Testes**: 59/59 continuam passando (nenhum novo — a API em si não ganhou testes automatizados nesta sessão, mesma decisão da Fase 7 para a CLI: é uma composição fina de peças já testadas individualmente, e a validação pedida foi feita manualmente contra a API rodando de verdade, documentada acima).
- **Nota sobre o banco real**: as validações desta sessão gravaram mais dados reais em `%LOCALAPPDATA%\MonitorMemoria\dados.db` (mais linhas em `pastas_revisadas`/`execucoes`, uma nova preferência para `D:\GO Dev\2 meses de namoro\assets` → `util`, um novo item de sucesso em `itens_quarentena`). Mesma decisão da sessão 9: não apaguei o banco (ação destrutiva não pedida) — documentado aqui para o usuário decidir se quer começar limpo antes de usar o software de verdade.
- **Próximo passo:** o vault não define uma Fase 9 explícita — as 8 fases planejadas na sessão 1 estão todas `[x]`. Sugestões para uma próxima sessão, em ordem de valor esperado: (1) resolver a inconsistência do "ambíguo (deixar pendente)" sinalizada nas sessões 9-10; (2) decidir e expandir `config/heuristics.json` com as regras identificadas como faltantes desde a Fase 2 (`.next`, `dist`, `build`, `.turbo`, `coverage`); (3) implementar restaurar/esvaziar quarentena (Fase 6/8, ainda não existe); (4) decidir a estratégia de cache por `LastWriteTime` (seção 6, em aberto desde a Fase 3); (5) começar de fato a UI no Claude Design consumindo `docs/api-contract.md`.

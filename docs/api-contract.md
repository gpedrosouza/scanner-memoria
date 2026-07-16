# Contrato da API — MonitorMemoria.Api

> Gerado na Fase 8 (sessão 10). Documenta a interface HTTP local que a futura UI (Claude Design)
> deve consumir. Ver VAULT.md seção 9, sessão 10, para a justificativa da escolha de HTTP local
> sobre named pipes / biblioteca referenciada diretamente.

## Visão geral

- **Transporte**: HTTP + JSON, servido em `http://127.0.0.1:5179` (loopback apenas — nunca exposto na rede).
- **Autenticação**: nenhuma. O processo só aceita conexões da própria máquina; não há multiusuário.
- **Serialização**: `camelCase` em todos os campos. Enums de domínio (`classificacao`, `origem`, `tipo`)
  serializam como texto em `snake_case` minúsculo (`"lixo_provavel"`, `"nome_pasta"`, etc.) via
  conversores customizados já usados no resto do engine (`ClassificacaoTexto`, `TipoRegraTexto`,
  `OrigemDecisaoTexto`). O campo `estado` (que só existe na API, não no engine) usa o mesmo estilo
  via um conversor genérico de enum para snake_case.
- **Modelo de execução**: uma varredura é iniciada e roda em segundo plano (pode levar minutos para
  raízes grandes); o cliente consulta o progresso via polling em `GET /varreduras/{id}`. Não há
  WebSocket/SSE nesta fase — é um gap conhecido, documentado na seção "Limitações conhecidas" abaixo.
- **Estado do processo**: o registro de varreduras em andamento vive em memória (`ConcurrentDictionary`)
  e é perdido se a API reiniciar. O que importa persiste de verdade no SQLite (`pastas_revisadas`,
  `preferencias_usuario`, `execucoes`, `itens_quarentena`) através dos mesmos repositórios usados
  pela CLI (Fase 7) — a API não duplica esse estado, só adiciona uma camada de acompanhamento
  efêmera por cima do motor já existente.

---

## Endpoints

### 1. Iniciar varredura

```
POST /varreduras
Content-Type: application/json
```

**Corpo da requisição:**
```json
{
  "caminho": "D:\\GO Dev\\MeuProjeto",
  "modo": "relatorio",
  "configHeuristicas": null
}
```

| Campo | Tipo | Obrigatório | Descrição |
|---|---|---|---|
| `caminho` | string | sim | Raiz a varrer. Caminho absoluto do Windows. |
| `modo` | string | não (padrão `"relatorio"`) | `"relatorio"` ou `"interativo"`. |
| `configHeuristicas` | string \| null | não | Caminho absoluto para um `heuristics.json` alternativo. Se omitido, usa `config/heuristics.json` relativo ao diretório de trabalho do processo da API — **ver limitação abaixo sobre esse default**. |

**Resposta de sucesso** — `201 Created`:
```json
{ "id": "16fe1589-d592-41ec-a111-d241a0d44d54" }
```

**Erros:**
- `400 Bad Request` — `modo` desconhecido, `caminho` não existe, ou `configHeuristicas` (explícito ou default) não existe:
  ```json
  { "erro": "Caminho não encontrado: D:\\Nao\\Existe" }
  ```

---

### 2. Consultar progresso

```
GET /varreduras/{id}
```

**Resposta** — `200 OK`:
```json
{
  "id": "16fe1589-d592-41ec-a111-d241a0d44d54",
  "estado": "concluida",
  "perguntaPendente": null,
  "relatorio": {
    "itens": [
      {
        "caminho": "D:\\GO Dev\\MeuProjeto\\node_modules",
        "tamanhoBytes": 291000000,
        "classificacao": "lixo_provavel",
        "justificativa": "Dependências reinstaláveis via npm install",
        "origem": "heuristica",
        "acessoNegado": false
      }
    ],
    "totalPastasAnalisadas": 2,
    "espacoRecuperavelMb": 291.0
  },
  "erro": null
}
```

| Campo | Tipo | Descrição |
|---|---|---|
| `estado` | string | Um de: `"em_andamento"`, `"aguardando_resposta"`, `"concluida"`, `"erro"`. Não há progresso percentual — só essas 4 fases (ver limitações). |
| `perguntaPendente` | objeto \| null | Presente só quando `estado = "aguardando_resposta"` (modo interativo, IA classificou uma pasta como `ambiguo`). Ver seção 3. |
| `relatorio` | objeto \| null | Presente só quando `estado = "concluida"`. `itens` já vem ordenado por `tamanhoBytes` decrescente. `classificacao`/`origem` são `null` quando `acessoNegado = true` (pasta que o scanner não conseguiu ler — nunca é classificada). |
| `erro` | string \| null | Presente só quando `estado = "erro"` — mensagem da exceção que interrompeu a varredura. |

**Erros:**
- `404 Not Found` — `id` não existe (nunca foi criado, ou a API foi reiniciada desde então).

**Valores de `origem`**: `"heuristica"` | `"preferencia"` | `"ia"` | `"usuario"`.
**Valores de `classificacao`**: `"util"` | `"lixo_provavel"` | `"ambiguo"`.

---

### 3. Responder pergunta pendente (modo interativo)

Só existe porque o modo interativo (seção 3.4 do vault) precisa de um jeito de a UI devolver a
decisão do usuário no meio de uma varredura em andamento. Não estava nos 4 itens literais da tarefa
da Fase 8, mas é uma consequência necessária de suportar os dois modos via HTTP.

```
POST /varreduras/{id}/respostas
Content-Type: application/json
```

**Corpo:**
```json
{ "classificacao": "util" }
```

`classificacao` deve ser `"util"`, `"lixo_provavel"` ou `"ambiguo"`.

**Resposta de sucesso**: `204 No Content` — a varredura retoma em segundo plano; consulte `GET /varreduras/{id}` novamente para ver se avançou para `concluida` ou parou em outra `perguntaPendente`.

**Erros:**
- `400 Bad Request` — `classificacao` desconhecida.
- `404 Not Found` — `id` não existe.
- `409 Conflict` — a varredura não está em modo interativo, ou não há pergunta pendente no momento (ex.: já foi respondida, ou ainda não chegou numa pasta ambígua).

**Efeito colateral importante**: responder uma pergunta pendente sempre grava uma `preferencia_usuario`
nova (`tipo: caminho`, escopada à pasta exata perguntada) — a mesma pasta não será perguntada de novo
em execuções futuras. Isso vale mesmo se a resposta for `"ambiguo"` (achado sinalizado na sessão 9,
ainda não resolvido — ver seção 6 do vault).

---

### 4. Listar candidatos a exclusão

```
GET /varreduras/{id}/candidatos
```

Só retorna algo útil depois que a varredura chegou a `"concluida"`.

**Resposta** — `200 OK`:
```json
[
  {
    "caminho": "D:\\GO Dev\\MeuProjeto\\node_modules",
    "tamanhoBytes": 291000000,
    "justificativa": "Dependências reinstaláveis via npm install"
  }
]
```

Já vem filtrado (só `lixo_provavel`) e ordenado por `tamanhoBytes` decrescente — é literalmente
`GeradorCandidatosExclusao.Gerar` (Fase 6) aplicado ao relatório da varredura.

**Erros:**
- `404 Not Found` — `id` não existe.
- `409 Conflict` — a varredura ainda não terminou.

---

### 5. Confirmar exclusão

```
POST /varreduras/{id}/exclusoes
Content-Type: application/json
```

**Corpo:**
```json
{ "caminhos": ["D:\\GO Dev\\MeuProjeto\\node_modules"] }
```

**Importante — confirmação explícita estrutural** (seção 3.6 do vault): `caminhos` deve conter o
valor **exato** de `caminho` como veio de `GET /varreduras/{id}/candidatos` — não há normalização
nem correspondência parcial. Um candidato cujo caminho não aparecer literalmente na lista é
silenciosamente ignorado (não é movido, não gera erro) — a UI precisa ecoar de volta exatamente o
que recebeu, não um caminho retitado ou renormalizado.

**Resposta** — `200 OK`:
```json
{
  "resultados": [
    {
      "caminhoOriginal": "D:\\GO Dev\\MeuProjeto\\node_modules",
      "sucesso": true,
      "caminhoQuarentena": "D:\\$MonitorMemoria.Quarentena\\20260715_221045723_1a46e428_node_modules",
      "erro": null
    }
  ]
}
```

Move de verdade (`Directory.Move`) para `{unidade}:\$MonitorMemoria.Quarentena\` — nunca apaga
definitivamente (decisão da Fase 6). Cada tentativa (sucesso ou falha) é logada em `itens_quarentena`
independentemente da resposta HTTP.

**Erros:**
- `404 Not Found` — `id` não existe.
- `409 Conflict` — a varredura ainda não terminou.

---

## Fluxo típico (modo relatório)

```
UI                                    API
│                                      │
├─ POST /varreduras ─────────────────►│  { id }
│                                      │
├─ GET /varreduras/{id} (polling) ───►│  estado: em_andamento
├─ GET /varreduras/{id} (polling) ───►│  estado: em_andamento
├─ GET /varreduras/{id} (polling) ───►│  estado: concluida + relatorio
│                                      │
├─ GET /varreduras/{id}/candidatos ──►│  [ candidatos ]
│                                      │
│  (usuário revisa e confirma alguns) │
├─ POST /varreduras/{id}/exclusoes ──►│  { resultados }
```

## Fluxo típico (modo interativo)

```
UI                                    API
│                                      │
├─ POST /varreduras (modo=interativo)►│  { id }
│                                      │
├─ GET /varreduras/{id} (polling) ───►│  estado: aguardando_resposta + perguntaPendente
│                                      │
│  (usuário decide util/lixo/ambíguo) │
├─ POST /varreduras/{id}/respostas ──►│  204
│                                      │
├─ GET /varreduras/{id} (polling) ───►│  estado: aguardando_resposta (outra pergunta) OU concluida
```

---

## Limitações conhecidas (honestas, não escondidas)

1. **Sem progresso percentual.** `estado` só tem 4 valores discretos — não há "37% concluído,
   142 de 380 pastas analisadas". O `Orquestrador` (Fase 5) não expõe um hook de progresso
   incremental; adicionar isso exigiria uma mudança na assinatura de `ExecutarAsync` (ex.: um
   `IProgress<T>`), o que não foi pedido nesta sessão e ficaria fora do escopo de "preparar o
   engine para consumo" — é uma otimização de UX razoável para uma sessão futura.
2. **Default de `configHeuristicas` depende de como o processo foi iniciado.** Achado real durante
   a validação manual desta sessão: `Environment.CurrentDirectory` do processo da API **não** é
   necessariamente a raiz do repositório — depende de como o executável é lançado (`dotnet run
   --project X` muda o diretório de trabalho para a pasta do próprio projeto; já rodar o `.dll`
   compilado diretamente, ou publicar como executável e fixar o `WorkingDirectory` no atalho/serviço
   que a inicia, preserva o diretório esperado). **Recomendação para quem for integrar a UI**: sempre
   enviar `configHeuristicas` explicitamente com caminho absoluto, não depender do default.
3. **Sem WebSocket/SSE.** Polling via `GET` é o único jeito de acompanhar o progresso. Para uma UI
   real isso é aceitável (intervalos de 1-2s), mas é uma limitação deliberada de escopo, não uma
   omissão por esquecimento.
4. **Estado de varreduras é perdido se a API reiniciar** (fica só em memória). Resultados já
   persistidos (relatório final, preferências, itens de quarentena) sobrevivem normalmente no SQLite;
   o que se perde é só o acompanhamento de uma varredura ainda em andamento no momento do restart.
5. **Sem CRUD de quarentena.** Não há endpoint para listar o conteúdo de `itens_quarentena`, restaurar
   um item, ou esvaziar a quarentena definitivamente — mesma lacuna já sinalizada na Fase 6, ainda
   não implementada.
6. **CORS liberado para qualquer origem.** Necessário para uma UI web servida de uma porta diferente
   (ex.: um dev server) conseguir chamar `fetch()` contra `127.0.0.1:5179` durante o desenvolvimento.
   Como a API só escuta em loopback, o risco prático é baixo, mas vale reconsiderar uma política mais
   restrita (origem fixa) quando a UI final tiver uma origem conhecida e estável.

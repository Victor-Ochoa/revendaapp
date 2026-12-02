# Módulo de Despesas — design

Data: 2026-12-02
Status: aprovado em brainstorming (domínio, telas, Home e relatórios)

## 1. Objetivo

Permitir que cada revenda registre e acompanhe suas **despesas** — contas fixas, combustível,
manutenção, IPVA, vales de funcionários, compra de estoque — com vencimento e pagamento
separados, vínculo com veículo/funcionário/produto/loja, visão no dashboard e relatório
analítico. Despesas **pagas** reduzem o lucro registrado.

O módulo é **multi-empresa**: todo dado é isolado por `EmpresaId` com o mesmo mecanismo das
demais entidades de domínio (filtro global + interceptor + testes de isolamento).

## 2. Fora de escopo

- Recorrência automática (geração de contas mensais por job). Contas mensais são lançadas
  avulsas; a UI oferece "duplicar" para repetir rapidamente.
- Acoplamento com estoque: despesa de compra de estoque é **só financeira** — não altera
  quantidade nem custo do produto. A única integração é o atalho "lançar despesa" no diálogo de
  movimentação (ver 6.2.1): ele cria a despesa na mesma transação da entrada, mas a entrada
  continua sendo um movimento de estoque independente. O vínculo com produto serve ao relatório.
- Anexos/nota fiscal (só foto de funcionário, que é cadastro).
- Centro de custo, orçamento e aprovação em duas etapas.
- Alterar o cálculo de lucro das vendas: o lucro bruto de vendas permanece como está; o
  líquido é uma leitura nova (dashboard e relatório de despesas).

## 3. Navegação e rotas

| Rota | Política | Conteúdo |
|---|---|---|
| `/despesas` | `ApenasEmpresa` | Lista, filtros, KPIs e ações (Nova/Editar/Pagar/Excluir) |
| `/configuracoes` (abas novas) | `ApenasAdmin` | Veículos, Funcionários, Tipos de Despesa |
| `/relatorios/despesas` | `ApenasEmpresa` | Relatório com período livre e filtros |
| `/` (Home) | `ApenasEmpresa` | Cards de despesas + lucro líquido |

Menu superior de domínio (`MainLayout.razor`) ganha o botão **Despesas** entre Estoque e
Relatórios. `/relatorios` ganha o card do relatório de despesas.

Ordem das abas de `/configuracoes`: **Minha Empresa**, **Veículos**, **Funcionários**,
**Tipos de Despesa**, **Usuários**, **Vendas**. A ordem é pinada em
`ConfiguracoesAbasTests` (o teste passa a assertar a lista completa, não só a primeira).

## 4. Domínio

### 4.1 Enum `VinculoDespesa`

```csharp
public enum VinculoDespesa { Nenhum, Veiculo, Funcionario, Produto }
```

`Nenhum` = despesa da loja (conta de luz, internet, telefone). Cada tipo de despesa declara
**um** vínculo; a despesa lançada só pode preencher o FK correspondente.

### 4.2 `Veiculo`

| Campo | Regra |
|---|---|
| `EmpresaId` | obrigatório (interceptor) |
| `Placa` | obrigatória, normalizada (maiúsculas, sem hífen/espaço), única por empresa |
| `Modelo` | obrigatório |
| `Marca` | opcional |
| `Ano` | opcional (1900..ano+1) |
| `MesVencimentoIpva` | 1..12, obrigatório (mês do IPVA) |
| `Observacao` | opcional |
| `Ativo` | default true; inativo não aparece ao lançar despesa, permanece no cadastro |

Métodos: `Atualizar(...)`, `Desativar()`, `Ativar()`. Construtor valida placa/modelo/mês.

### 4.3 `Funcionario`

| Campo | Regra |
|---|---|
| `EmpresaId` | obrigatório |
| `Nome` | obrigatório |
| `Cargo` | obrigatório |
| `Descricao` | opcional |
| `Foto` | opcional, base64 data-uri, limite ~500KB (mesmo do logo) |
| `UsuarioId` | opcional, `Guid?` — vínculo ao usuário do sistema, **sem FK/navegação** |
| `Ativo` | default true |

O vínculo `UsuarioId` é validado no handler: o usuário precisa existir, estar na **mesma
empresa** (`ApplicationUser.EmpresaId == tenant`) e não estar vinculado a outro funcionário da
empresa. A tabela do Identity não tem filtro global — esta é a única checagem manual de tenant
do módulo.

### 4.4 `TipoDespesa`

| Campo | Regra |
|---|---|
| `EmpresaId` | obrigatório |
| `Nome` | obrigatório, único por empresa (case-insensitive) |
| `Vinculo` | `VinculoDespesa`, default `Nenhum` |
| `Ativo` | default true |
| `Padrao` | marca os tipos semeados (permite distinguir e não re-semear) |

Tipos semeados ao criar a empresa (e por rotina idempotente para empresas existentes):

| Nome | Vínculo |
|---|---|
| Conta de luz | Nenhum |
| Conta de água | Nenhum |
| Internet | Nenhum |
| Telefone da loja | Nenhum |
| Combustível | Veiculo |
| Manutenção de veículo | Veiculo |
| IPVA | Veiculo |
| Vale para funcionário | Funcionario |
| Compra de estoque | Produto |
| Outras despesas | Nenhum |

Tipo em uso (com despesas não excluídas) **não pode ser excluído** — apenas desativado.
Tipo com `Padrao = true` também não pode ser excluído.

### 4.5 `Despesa`

| Campo | Regra |
|---|---|
| `EmpresaId` | obrigatório |
| `Descricao` | obrigatória |
| `TipoDespesaId` | obrigatório; o tipo precisa ser da empresa |
| `Valor` | `> 0` |
| `DataVencimento` | `DateOnly`, obrigatória |
| `DataPagamento` | `DateOnly?`; `null` = em aberto; `>= DataVencimento` não é exigido (pode pagar adiantado) |
| `VeiculoId?` / `FuncionarioId?` / `ProdutoId?` | no máximo **um** preenchido, e só o compatível com `TipoDespesa.Vinculo` |
| `QuemLancouUsuarioId` / `QuemLancouNome` | snapshot do usuário autenticado (nunca vem do corpo) |
| `Observacao` | opcional |
| `CriadaEm` | `DateTime` UTC (carimbo de criação) |
| `ExcluidaEm` | `DateTime?` — exclusão lógica |

Regras:
- `Pagar(dataPagamento)`: só permitido se ainda não paga; grava a data.
- `Reabrir()`: limpa `DataPagamento` (usado ao desfazer um pagamento equivocado).
- `AtualizarValor/Descricao/Tipo/Vinculo`: permitido mesmo se paga; o lucro é derivado, então
  recalcula sozinho.
- `Excluir()`: grava `ExcluidaEm`; despesa excluída não entra em nenhuma soma.

### 4.6 Status (derivado, não gravado)

```csharp
enum StatusDespesa { EmAberto, Atrasada, Paga }
```

`Paga` se `DataPagamento != null`; senão `Atrasada` se `DataVencimento < hoje(Brasília)`;
senão `EmAberto`. Derivação em helper compartilhado (`StatusDespesaHelper`), usado por tela,
dashboard e relatório.

## 5. Isolamento multi-empresa (requisito de primeira classe)

1. **Filtro global + interceptor.** As quatro entidades entram em
   `AppDbContext.OnModelCreating` (`HasQueryFilter`) e em
   `SetEmpresaIdInterceptor.EntidadesDeDominio`. `FiltrosGlobaisTests` passa de **10 para 14**
   entidades filtradas — a trava contra esquecimento.
2. **FKs validados pelo DbSet filtrado.** `TipoDespesaId`, `VeiculoId`, `FuncionarioId` e
   `ProdutoId` são resolvidos com `db.<DbSet>.FirstOrDefaultAsync(...)`; id de outra empresa
   devolve `null` e o handler recusa com erro de validação. Proibido `IgnoreQueryFilters()` em
   qualquer leitura de despesa.
3. **Usuário vinculado ao funcionário** validado à mão contra `ApplicationUser.EmpresaId`
   (Identity não é filtrado).
4. **"Quem lançou"** vem de `UsuarioAtual.ObterAsync`, nunca do formulário.
5. **Provas de isolamento** em `TenancyIsolationTests`: empresa A não lista, não abre, não paga,
   não exclui e não vincula despesa/veículo/funcionário/tipo/produto de B.
6. **Seed de tipos** é por empresa e idempotente por empresa (mesmo guard do `SeedDemoData`).

## 6. Contratos (Mediator)

### 6.1 Cadastros (Configurações)

```
CriarVeiculoCommand(Placa, Modelo, Marca?, Ano?, MesVencimentoIpva, Observacao?) -> Guid
EditarVeiculoCommand(Id, ...) -> bool
AlternarVeiculoCommand(Id) -> bool           // ativa/inativa
ListarVeiculosQuery(IncluirInativos=false) -> IReadOnlyList<VeiculoListItem>

CriarFuncionarioCommand(Nome, Cargo, Descricao?, Foto?, UsuarioId?) -> Guid
EditarFuncionarioCommand(Id, ...) -> bool
AlternarFuncionarioCommand(Id) -> bool
ListarFuncionariosQuery(IncluirInativos=false) -> IReadOnlyList<FuncionarioListItem>

CriarTipoDespesaCommand(Nome, Vinculo) -> Guid
EditarTipoDespesaCommand(Id, Nome, Vinculo) -> bool
AlternarTipoDespesaCommand(Id) -> bool
ExcluirTipoDespesaCommand(Id) -> bool        // recusa se em uso ou Padrao
ListarTiposDespesaQuery(IncluirInativos=false) -> IReadOnlyList<TipoDespesaListItem>
```

Todos os handlers começam com `tenant.EmpresaIdRequerida(...)` e chamam
`usuario.RequerAdminAsync()` nas mutações.

### 6.2 Despesas

```
RegistrarDespesaCommand(Descricao, TipoDespesaId, Valor, DataVencimento, DataPagamento?,
                        VeiculoId?, FuncionarioId?, ProdutoId?, Observacao?) -> Guid
EditarDespesaCommand(Id, ...) -> bool
PagarDespesaCommand(Id, DateOnly DataPagamento) -> bool
ReabrirDespesaCommand(Id) -> bool
ExcluirDespesaCommand(Id) -> bool
ListarDespesasQuery(FiltroDespesas) -> IReadOnlyList<DespesaListItem>
ObterResumoDespesasQuery(FiltroDespesas) -> ResumoDespesas   // KPIs da tela
```

`FiltroDespesas(StatusDespesa? Status, Guid? TipoDespesaId, DateOnly? De, DateOnly? Ate)`.

### 6.2.1 Atalho "lançar despesa" na movimentação de estoque

`RegistrarMovimentacaoEstoqueCommand` ganha parâmetros opcionais:

```csharp
public sealed record RegistrarMovimentacaoEstoqueCommand(
    Guid ProdutoId,
    TipoMovimentacaoEstoque Tipo,
    int Quantidade,
    string? Motivo,
    decimal? ValorDespesa = null,
    DateOnly? DataVencimentoDespesa = null,
    bool DespesaPagaNoAto = true) : ICommand<bool>;
```

Regras:

| Situação | Comportamento |
|---|---|
| `ValorDespesa` nulo | comportamento atual, inalterado |
| `ValorDespesa` preenchido com `Tipo != Entrada` | validação recusa ("despesa de compra só na entrada") |
| `ValorDespesa <= 0` | validação recusa |
| `DataVencimentoDespesa` nula | usa a data da movimentação (`hoje`, dia civil de Brasília) |
| `ValorDespesa` preenchido, sem tipo de vínculo `Produto` ativo | recusa com mensagem pedindo para criar o tipo |

A despesa é criada com: `TipoDespesa` de vínculo `Produto` (o primeiro ativo, normalmente o
semeado "Compra de estoque"), `ProdutoId` do movimento e `Descricao` =
`"Compra de {Quantidade} {ProdutoNome}"`.

**Pagamento na criação:** `DespesaPagaNoAto` decide o estado inicial da despesa:

| `DespesaPagaNoAto` | `DataPagamento` | `DataVencimento` |
|---|---|---|
| `true` (à vista) | igual à data da movimentação | igual à data da movimentação |
| `false` (boleto / a prazo) | `null` (em aberto) | a informada; se nula, **validação recusa** |

Ou seja, ao desmarcar "paga", o vencimento deixa de ser opcional — é ele que alimenta o card
"a vencer" e o status atrasado até o operador pagar na tela de despesas.

Transacionalidade: a despesa é adicionada ao mesmo `DbContext` e gravada no **mesmo
`SaveChangesAsync`** da movimentação. Ou as duas linhas entram, ou nenhuma — não existe estado
com estoque movimentado e sem despesa. O handler continua começando por
`EmpresaIdRequerida` e `RequerAdminAsync`.

UI (`MovimentarEstoqueDialog.razor`): quando `Tipo == Entrada`, exibe um `MudCheckBox`
"Lançar despesa desta compra". Marcado, revela `Valor` (numérico, obrigatório > 0),
`Vencimento` e um segundo `MudCheckBox` **"Já está paga (à vista)"**, marcado por padrão.
Desmarcando "já está paga", o vencimento passa a ser obrigatório e a despesa nasce em aberto.
Desmarcado o "lançar despesa" (padrão), o diálogo se comporta como hoje.

O relatório de despesas com filtro `ProdutoId` passa a responder "quanto do produto A foi
comprado no mês" tanto por despesas lançadas na tela de despesas quanto pelo atalho do estoque.

### 6.3 Dashboard

`ObterDashboardQuery` ganha:

```csharp
decimal DespesasPagasNoPeriodo,
decimal DespesasEmAbertoTotal,      // todas as em aberto, independente do período
int DespesasAtrasadasQuantidade,
decimal DespesasAtrasadasTotal,
int DespesasAVencerQuantidade,      // vencimento nos próximos 7 dias
decimal DespesasAVencerTotal,
decimal LucroLiquido               // LucroTotal - DespesasPagasNoPeriodo
```

`LucroTotal` continua sendo o lucro bruto de vendas. A Home exibe os dois cards.

### 6.4 Relatório

```
ObterRelatorioDespesasQuery(
    DateOnly De, DateOnly Ate,
    Guid? TipoDespesaId, Guid? VeiculoId, Guid? FuncionarioId, Guid? ProdutoId,
    Guid? QuemLancouUsuarioId, StatusDespesa? Status) -> RelatorioDespesasResult

RelatorioDespesasResult(
    decimal TotalGeral, int Quantidade,
    IReadOnlyList<DespesaPorTipo>,        // tipo, qtd, total
    IReadOnlyList<DespesaPorVinculo>,     // rótulo do vínculo (veículo X / funcionário Y / produto Z), qtd, total
    IReadOnlyList<DespesaPorStatus>,      // pago / em aberto / atrasado
    IReadOnlyList<DespesaDetalheLinha>,   // lista detalhada
    decimal LucroVendasReconhecido,       // no período, para o resumo líquido
    decimal LucroLiquido)
```

Critério de data no relatório: despesa entra se **`DataPagamento` no intervalo** (quando paga)
ou, quando o filtro é `EmAberto`/`Atrasada`, se `DataVencimento` no intervalo. A regra é
explícita na UI ("período por data de pagamento; contas em aberto por vencimento").

## 7. UI

### 7.1 `/despesas`

- KPIs: **Em aberto**, **Atrasadas**, **Pagas no período**.
- Filtros: status, período (mês atual por padrão, "todas"), tipo.
- Tabela: descrição, tipo, vínculo, vencimento, pagamento, valor, status (chip), quem lançou.
- Ações: Nova, Editar, Pagar, Excluir. Para Vendedor ficam **visíveis e desabilitadas** com
  tooltip "Apenas administradores" (padrão de `EstoqueLista.razor`).
- Dialog de lançar/editar: tipo primeiro; o campo de vínculo correspondente aparece e os
  demais somem. Vencimento obrigatório; pagamento opcional.
- Após mutação, chama `DespesasAtualizadasNotifier.NotificarDespesaAtualizada()` aguardando a
  propagação (mesmo padrão do `VendasAtualizadasNotifier`).

### 7.2 Abas de Configurações

- **Veículos**: tabela com placa/modelo/mês IPVA, criar/editar, ativar/inativar.
- **Funcionários**: tabela com foto (avatar), nome, cargo, usuário vinculado; criar/editar com
  upload de foto no padrão do logo.
- **Tipos de Despesa**: tabela com nome/vínculo, criar/editar, ativar/inativar, excluir
  (bloqueado se em uso ou padrão).

### 7.3 Home

Cards novos (além dos existentes):

| Card | Conteúdo |
|---|---|
| Lucro de vendas | valor atual (`LucroTotal`), rótulo ajustado |
| Lucro líquido | `LucroTotal − DespesasPagasNoPeriodo`, subtítulo com as duas parcelas |
| Despesas atrasadas | quantidade + total em aberto vencido |
| A vencer (7 dias) | quantidade + total |

A Home assina `DespesasAtualizadasNotifier` além do de vendas.

### 7.4 Relatório

Card em `/relatorios` e página `/relatorios/despesas` com período livre (dia/semana/mês/
intervalo), filtros de tipo, veículo, funcionário, produto, quem lançou e status; blocos por
tipo, por vínculo, por status e lista detalhada; rodapé com lucro de vendas, despesas pagas e
lucro líquido.

## 8. Migração, seed e auditoria

- Migração `Despesas` cria `Veiculos`, `Funcionarios`, `TiposDespesa`, `Despesas` com
  `EmpresaId NOT NULL`, FKs e índices:
  - `(EmpresaId, Placa)` único em `Veiculos`
  - `(EmpresaId, lower(Nome))` único em `TiposDespesa`
  - `(EmpresaId, DataVencimento)` e `(EmpresaId, DataPagamento)` em `Despesas`
  - `(EmpresaId, ExcluidaEm)` em `Despesas`
- `SeedDemoData` passa a criar veículo, funcionário, tipos e algumas despesas (pagas e em
  aberto) na empresa demo, incluindo uma compra de estoque com despesa vinculada a um produto.
- Rotina idempotente `SemearTiposDespesaPadrao` roda no startup para cada empresa sem tipos.
- Auditoria: `RegistroAuditoria.Acoes` ganha `DespesaRegistrada` (também na despesa criada pelo
  atalho da movimentação de estoque), `DespesaEditada`, `DespesaPaga`, `DespesaReaberta`,
  `DespesaExcluida` e as ações de veículo/funcionário/tipo (`Criado`/`Editado`/`Inativado`/
  `Reativado`, mais `TipoDespesaExcluido`), gravadas com `EmpresaId` explícito e `Origem = App`, no
  mesmo `SaveChanges` da mutação. Edição sem alteração real não grava; o retrato "antes → depois"
  inclui **todo** campo editável (ano/observação do veículo, descrição do funcionário, id do
  cadastro vinculado à despesa) e a foto do funcionário entra só como "com foto"/"sem foto".

## 9. Testes

Unitários (`RevendaApp.UnitTests`, InMemory):
- Validators: valor ≤ 0, vínculo incompatível, vínculo ausente quando o tipo exige, pagamento
  nulo, foto acima do limite, placa inválida, mês IPVA fora de 1..12.
- Handlers: pagar, reabrir, excluir (lógico), editar paga, bloqueio de tipo em uso, cálculo de
  `LucroLiquido`, `StatusDespesaHelper`.
- Movimentação com despesa: valor preenchido em `Saida`/`Ajuste` é recusado; valor ≤ 0 recusado;
  despesa criada com `ProdutoId` e tipo de vínculo `Produto`; falha ao criar a despesa não deixa
  a movimentação gravada (mesmo `SaveChanges`); `DespesaPagaNoAto = true` gera `DataPagamento`
  preenchida e `false` gera despesa em aberto, recusando vencimento nulo.
- `FiltrosGlobaisTests`: 14 entidades com filtro.
- `ConfiguracoesAbasTests`: ordem completa das abas.

Integração (`RevendaApp.IntegrationTests`, Postgres real):
- CRUD de veículo/funcionário/tipo/despesa.
- `TenancyIsolationTests`: A não vê/paga/vincula dados de B (inclui vínculo com usuário de
  outra empresa).
- Relatório com cada filtro e período livre.
- Dashboard: despesa paga fora do período não altera o líquido; atrasada conta em atrasadas.
- Seed idempotente por empresa.

## 10. Riscos e mitigação

| Risco | Mitigação |
|---|---|
| Vazamento entre empresas por FK | validação pelo DbSet filtrado + testes de isolamento |
| Lucro "mudar" sem explicação | dois cards (bruto e líquido) com subtítulo das parcelas |
| Ambiguidade de período no relatório | regra explícita: pago por data de pagamento; aberto por vencimento |
| Foto grande estourar payload | limite ~500KB, mesmo validador do logo |
| Sessão do circuito com DbContext | mutações passam pelo Mediator (semáforo do circuito) como todo o resto |
| Atalho do estoque virar dependência dura | parâmetro opcional no comando; sem ele o fluxo atual fica idêntico e os testes existentes continuam válidos |
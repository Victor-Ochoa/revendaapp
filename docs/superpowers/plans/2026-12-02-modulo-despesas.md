# Módulo de Despesas — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Adicionar ao Revenda.App o módulo de despesas (veículos, funcionários, tipos de despesa, lançamento/pagamento, atalho na movimentação de estoque, cards na Home e relatório analítico), isolado por empresa.

**Architecture:** Vertical Slice Architecture no `RevendaApp.Web/Features/Despesas/<CasoDeUso>`, entidades em `RevendaApp.Domain`, configuração EF e migração em `RevendaApp.Infrastructure`. Isolamento por `EmpresaId` com filtro global + `SetEmpresaIdInterceptor`, igual às 10 entidades existentes.

**Tech Stack:** .NET 10, EF Core 10 + Npgsql, Mediator (martinothamar), FluentValidation, MudBlazor (Interactive Server), xUnit 2.9.3 (VSTest), bUnit, Aspire 13.6.5.

**Spec:** `docs/superpowers/specs/2026-12-02-despesas-design.md`

## Global Constraints

- `TargetFramework` = `net10.0`; SDK `10.0.400` (`global.json`). Não altere a stack.
- Todas as versões NuGet em `Directory.Packages.props` (Central Package Management). Nenhuma dependência nova é necessária neste módulo.
- Toda entidade de domínio nova precisa de: `EmpresaId`, `HasQueryFilter` no `AppDbContext`, entrada em `SetEmpresaIdInterceptor.EntidadesDeDominio` e atualização de `FiltrosGlobaisTests` (10 → 14 entidades filtradas).
- Todo handler de domínio começa por `_ = tenant.EmpresaIdRequerida("<ação>")`; toda mutação chama `await usuarioAutenticado.RequerAdminAsync(cancellationToken)`.
- Nunca use `IgnoreQueryFilters()` em leitura de despesa ou de seus cadastros.
- "Quem lançou" vem de `UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken)`, nunca do formulário.
- Datas de vencimento/pagamento são `DateOnly`. "Hoje" é o dia civil de Brasília: `DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(DateTime.UtcNow))`.
- Textos de UI e de domínio em pt-BR; tipos/namespaces em C# PascalCase.
- `dotnet format RevendaApp.slnx --no-restore --verify-no-changes` deve passar antes de cada commit.
- Commits em Conventional Commits, sujeito ≤ 72 caracteres, com a linha `Co-Authored-By: Claude Code <noreply@anthropic.com>`.
- Nunca `git add .` — stage explícito.

## Review Focus

- **Despesa de outra empresa por id forjado** (vínculo `TipoDespesaId`/`VeiculoId`/`FuncionarioId`/`ProdutoId`): deve ser recusada como "não encontrado", nunca gravada. Testado na Task 7 (unitário com dois tenants InMemory) e Task 13 (integração).
- **Funcionário vinculado a usuário de outra empresa**: `ApplicationUser` não é filtrado pelo tenant, então a checagem é manual. Testado na Task 5.
- **Falha ao gravar a despesa deixando a movimentação de estoque gravada** (ou o inverso): as duas linhas usam o mesmo `SaveChangesAsync`. Testado na Task 8.
- **Despesa paga com data fora do período mudando o lucro líquido**: o líquido só soma `DataPagamento` dentro do período. Testado na Task 9.
- **Período do relatório ambíguo** (pago por pagamento, aberto por vencimento): regra explícita e testada na Task 10.

---

### Task 1: Domínio — enum de vínculo, status e entidades

**Files:**
- Create: `src/RevendaApp.Domain/Enums/VinculoDespesa.cs`
- Create: `src/RevendaApp.Domain/Enums/StatusDespesa.cs`
- Create: `src/RevendaApp.Domain/Entities/Veiculo.cs`
- Create: `src/RevendaApp.Domain/Entities/Funcionario.cs`
- Create: `src/RevendaApp.Domain/Entities/TipoDespesa.cs`
- Create: `src/RevendaApp.Domain/Entities/Despesa.cs`
- Create: `src/RevendaApp.Web/Common/StatusDespesaHelper.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/DominioDespesasTests.cs`

**Interfaces:**
- Consumes: nada (primeira task).
- Produces:
  - `enum VinculoDespesa { Nenhum, Veiculo, Funcionario, Produto }`
  - `enum StatusDespesa { EmAberto, Atrasada, Paga }`
  - `Veiculo(string placa, string modelo, int mesVencimentoIpva, string? marca = null, int? ano = null, string? observacao = null)`; `void Atualizar(...)`; `void Ativar()`; `void Desativar()`; `static string NormalizarPlaca(string)`; props `Placa, Modelo, Marca, Ano, MesVencimentoIpva, Observacao, Ativo, EmpresaId, Id`
  - `Funcionario(string nome, string cargo, string? descricao = null, string? foto = null, Guid? usuarioId = null)`; `void Atualizar(string nome, string cargo, string? descricao, string? foto)`; `void VincularUsuario(Guid?)`; `void Ativar()`; `void Desativar()`; props `Nome, Cargo, Descricao, Foto, UsuarioId, Ativo, CriadoEm`
  - `TipoDespesa(string nome, VinculoDespesa vinculo, bool padrao = false)`; `void Atualizar(string nome, VinculoDespesa vinculo)`; `void Ativar()`; `void Desativar()`; props `Nome, NomeNormalizado, Vinculo, Ativo, Padrao`
  - `Despesa(string descricao, Guid tipoDespesaId, decimal valor, DateOnly dataVencimento, DateOnly? dataPagamento = null, Guid? veiculoId = null, Guid? funcionarioId = null, Guid? produtoId = null, Guid? quemLancouUsuarioId = null, string quemLancouNome = "sistema", string? observacao = null)`; `void Pagar(DateOnly data)`; `void Reabrir()`; `void Atualizar(string descricao, Guid tipoDespesaId, decimal valor, DateOnly dataVencimento, Guid? veiculoId, Guid? funcionarioId, Guid? produtoId, string? observacao)`; `void Excluir(DateTime? agora = null)`; `bool EstaPaga`; `StatusDespesa Status(DateOnly hoje)`; props `Descricao, TipoDespesaId, TipoDespesa, Valor, DataVencimento, DataPagamento, VeiculoId, FuncionarioId, ProdutoId, QuemLancouUsuarioId, QuemLancouNome, Observacao, CriadaEm, ExcluidaEm`
  - `static class StatusDespesaHelper { static StatusDespesa Calcular(DateOnly? dataPagamento, DateOnly dataVencimento, DateOnly hoje) }`

- [ ] **Step 1: Write the failing test**

```csharp
// tests/RevendaApp.UnitTests/Features/Despesas/DominioDespesasTests.cs
public class DominioDespesasTests
{
    [Fact]
    public void Placa_e_normalizada_para_maiusculas_sem_separadores()
    {
        var veiculo = new Veiculo("abc-1d23", "Fiorino", mesVencimentoIpva: 3);
        Assert.Equal("ABC1D23", veiculo.Placa);
        Assert.True(veiculo.Ativo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Mes_do_ipva_fora_de_1_a_12_lanca(int mes)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new Veiculo("ABC1234", "Fiorino", mes));

    [Fact]
    public void Despesa_exige_valor_positivo()
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Despesa("Luz", Guid.NewGuid(), 0m, new DateOnly(2026, 12, 10)));

    [Fact]
    public void Despesa_paga_e_reaberta_alternam_o_status()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));
        Assert.Equal(StatusDespesa.EmAberto, despesa.Status(new DateOnly(2026, 12, 1)));
        Assert.Equal(StatusDespesa.Atrasada, despesa.Status(new DateOnly(2026, 12, 11)));

        despesa.Pagar(new DateOnly(2026, 12, 9));
        Assert.True(despesa.EstaPaga);
        Assert.Equal(StatusDespesa.Paga, despesa.Status(new DateOnly(2026, 12, 11)));

        despesa.Reabrir();
        Assert.Null(despesa.DataPagamento);
        Assert.Equal(StatusDespesa.Atrasada, despesa.Status(new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void Pagar_duas_vezes_lanca()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));
        despesa.Pagar(new DateOnly(2026, 12, 9));
        Assert.Throws<InvalidOperationException>(() => despesa.Pagar(new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void Excluir_marca_ExcluidaEm_e_status_continua_calculavel()
    {
        var despesa = new Despesa("Luz", Guid.NewGuid(), 100m, new DateOnly(2026, 12, 10));
        despesa.Excluir(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        Assert.NotNull(despesa.ExcluidaEm);
    }

    [Fact]
    public void Tipo_despesa_normaliza_nome_para_busca_case_insensitive()
    {
        var tipo = new TipoDespesa("  Conta de Luz ", VinculoDespesa.Nenhum);
        Assert.Equal("Conta de Luz", tipo.Nome);
        Assert.Equal("conta de luz", tipo.NomeNormalizado);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DominioDespesasTests`
Expected: FAIL — tipos `Veiculo`, `Despesa`, etc. não existem.

- [ ] **Step 3: Implement the entities**

Regras de implementação:
- `Veiculo`: `NormalizarPlaca` remove tudo que não for letra/dígito e faz `ToUpperInvariant()`; placa vazia após normalizar → `ArgumentException`; `MesVencimentoIpva` fora de 1..12 → `ArgumentOutOfRangeException`; `Ano` preenchido deve estar em 1900..(ano atual + 1).
- `Funcionario`: `Nome` e `Cargo` obrigatórios (trim); `CriadoEm = DateTime.UtcNow`.
- `TipoDespesa`: `Nome` obrigatório (trim); `NomeNormalizado = Nome.ToLowerInvariant()` calculado no setter.
- `Despesa`: `Valor <= 0` → `ArgumentOutOfRangeException`; `Descricao` obrigatória; `Pagar` com `EstaPaga` → `InvalidOperationException("A despesa já está paga.")`; `Reabrir` idempotente (se não paga, no-op); `Excluir` grava `ExcluidaEm = agora ?? DateTime.UtcNow` (idempotente).
- `StatusDespesaHelper.Calcular`: paga se `dataPagamento != null`; atrasada se `dataVencimento < hoje`; senão em aberto.
- Construtor privado vazio em cada entidade para o EF.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DominioDespesasTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Domain/Enums/VinculoDespesa.cs src/RevendaApp.Domain/Enums/StatusDespesa.cs \
  src/RevendaApp.Domain/Entities/Veiculo.cs src/RevendaApp.Domain/Entities/Funcionario.cs \
  src/RevendaApp.Domain/Entities/TipoDespesa.cs src/RevendaApp.Domain/Entities/Despesa.cs \
  src/RevendaApp.Web/Common/StatusDespesaHelper.cs \
  tests/RevendaApp.UnitTests/Features/Despesas/DominioDespesasTests.cs
git commit -m "feat: entidades de dominio do modulo de despesas"
```

---

### Task 2: Persistência — configurações EF, filtros, interceptor e migração

**Files:**
- Create: `src/RevendaApp.Infrastructure/Configurations/VeiculoConfiguration.cs`
- Create: `src/RevendaApp.Infrastructure/Configurations/FuncionarioConfiguration.cs`
- Create: `src/RevendaApp.Infrastructure/Configurations/TipoDespesaConfiguration.cs`
- Create: `src/RevendaApp.Infrastructure/Configurations/DespesaConfiguration.cs`
- Modify: `src/RevendaApp.Infrastructure/AppDbContext.cs` (DbSets + 4 filtros)
- Modify: `src/RevendaApp.Infrastructure/Tenancy/SetEmpresaIdInterceptor.cs:28-40`
- Modify: `tests/RevendaApp.UnitTests/Tenancy/FiltrosGlobaisTests.cs:35-50`
- Create: `src/RevendaApp.Infrastructure/Migrations/<timestamp>_Despesas.cs` (gerada)

**Interfaces:**
- Consumes: entidades da Task 1.
- Produces: `AppDbContext.Veiculos`, `.Funcionarios`, `.TiposDespesa`, `.Despesas` (todos `DbSet<T>`); tabelas `Veiculos`, `Funcionarios`, `TiposDespesa`, `Despesas`.

- [ ] **Step 1: Write the failing test**

Em `FiltrosGlobaisTests.cs`, acrescente às listas:

```csharp
// ComFiltroEsperado — adicionar (ordem alfabética):
"Despesa",
"Funcionario",
"TipoDespesa",
"Veiculo",
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~FiltrosGlobaisTests`
Expected: FAIL — as entidades não existem no modelo ainda.

- [ ] **Step 3: Implement DbSets, filtros, configurações e interceptor**

No `AppDbContext`, junto aos outros DbSets:

```csharp
public DbSet<Veiculo> Veiculos => Set<Veiculo>();
public DbSet<Funcionario> Funcionarios => Set<Funcionario>();
public DbSet<TipoDespesa> TiposDespesa => Set<TipoDespesa>();
public DbSet<Despesa> Despesas => Set<Despesa>();
```

Em `OnModelCreating`, junto aos filtros existentes:

```csharp
builder.Entity<Veiculo>().HasQueryFilter(v => _empresaId == null || v.EmpresaId == _empresaId);
builder.Entity<Funcionario>().HasQueryFilter(f => _empresaId == null || f.EmpresaId == _empresaId);
builder.Entity<TipoDespesa>().HasQueryFilter(t => _empresaId == null || t.EmpresaId == _empresaId);
builder.Entity<Despesa>().HasQueryFilter(d => _empresaId == null || d.EmpresaId == _empresaId);
```

No interceptor, adicione os 4 tipos ao array `EntidadesDeDominio` e atualize o comentário "todas as 10 tabelas" para 14.

Configurações EF (`IEntityTypeConfiguration<T>`), padrão do projeto:
- `Veiculo`: `Placa` `HasMaxLength(10).IsRequired()`; índice único `(EmpresaId, Placa)`; `Modelo` `HasMaxLength(120).IsRequired()`; `Marca` `HasMaxLength(80)`; `Observacao` `HasMaxLength(500)`.
- `Funcionario`: `Nome` 150, `Cargo` 100, `Descricao` 500, `Foto` sem limite (texto); índice `(EmpresaId, Nome)`; `UsuarioId` sem FK (comentário explicando que a validação de empresa é no handler).
- `TipoDespesa`: `Nome` 120; `NomeNormalizado` 120; índice único `(EmpresaId, NomeNormalizado)`.
- `Despesa`: `Descricao` 300; `Valor` `HasPrecision(18, 2)`; FKs `TipoDespesaId` (Restrict), `VeiculoId`/`FuncionarioId`/`ProdutoId` (`IsRequired(false)`, `OnDelete(DeleteBehavior.Restrict)`); índices `(EmpresaId, DataVencimento)`, `(EmpresaId, DataPagamento)`, `(EmpresaId, ExcluidaEm)`, `(EmpresaId, TipoDespesaId)`, `(EmpresaId, QuemLancouUsuarioId)`.

- [ ] **Step 4: Generate and review the migration**

Run: `dotnet-ef migrations add Despesas --project src/RevendaApp.Infrastructure --startup-project src/RevendaApp.Infrastructure -o Migrations`
Expected: arquivos `*_Despesas.cs` + `.Designer.cs` criados. Confira no `Up` que as 4 tabelas têm `EmpresaId` NOT NULL, os índices únicos e as FKs Restrict.

- [ ] **Step 5: Run tests**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~FiltrosGlobaisTests`
Expected: PASS (4 testes verdes, incluindo os dois de interceptor).

- [ ] **Step 6: Commit**

```bash
git add src/RevendaApp.Infrastructure/Configurations/VeiculoConfiguration.cs \
  src/RevendaApp.Infrastructure/Configurations/FuncionarioConfiguration.cs \
  src/RevendaApp.Infrastructure/Configurations/TipoDespesaConfiguration.cs \
  src/RevendaApp.Infrastructure/Configurations/DespesaConfiguration.cs \
  src/RevendaApp.Infrastructure/AppDbContext.cs \
  src/RevendaApp.Infrastructure/Tenancy/SetEmpresaIdInterceptor.cs \
  src/RevendaApp.Infrastructure/Migrations/ \
  tests/RevendaApp.UnitTests/Tenancy/FiltrosGlobaisTests.cs
git commit -m "feat: persistencia e isolamento por empresa das despesas"
```

---

### Task 3: Slice de veículos (Configurações)

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/CriarVeiculoCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/CriarVeiculoCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/EditarVeiculoCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/EditarVeiculoCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/AlternarVeiculoCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/AlternarVeiculoCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/ListarVeiculosQuery.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/ListarVeiculosQueryHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/VeiculoCommandValidator.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/VeiculosHandlerTests.cs`

**Interfaces:**
- Consumes: `Veiculo` (Task 1), `AppDbContext.Veiculos` (Task 2).
- Produces:
  - `record CriarVeiculoCommand(string Placa, string Modelo, int MesVencimentoIpva, string? Marca = null, int? Ano = null, string? Observacao = null) : ICommand<Guid>`
  - `record EditarVeiculoCommand(Guid Id, string Placa, string Modelo, int MesVencimentoIpva, string? Marca = null, int? Ano = null, string? Observacao = null) : ICommand<bool>`
  - `record AlternarVeiculoCommand(Guid Id) : ICommand<bool>`
  - `record ListarVeiculosQuery(bool IncluirInativos = false) : IQuery<IReadOnlyList<VeiculoListItem>>`
  - `record VeiculoListItem(Guid Id, string Placa, string Modelo, string? Marca, int? Ano, int MesVencimentoIpva, bool Ativo)`

- [ ] **Step 1: Write the failing test**

```csharp
public class VeiculosHandlerTests
{
    [Fact]
    public async Task Criar_veiculo_com_placa_duplicada_na_empresa_lanca()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var handler = new CriarVeiculoCommandHandler(db, new FakeTenantContext(TenantTeste.EmpresaId));
        await handler.Handle(new CriarVeiculoCommand("ABC1234", "Fiorino", 3), default);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handler.Handle(new CriarVeiculoCommand("abc-1234", "Saveiro", 4), default));
    }

    [Fact]
    public async Task Listar_nao_ve_veiculo_de_outra_empresa()
    {
        const string banco = "veiculos-isolamento";
        using var dbA = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        using var dbB = InMemoryDbContextFactory.Create(Guid.NewGuid(), banco);

        await new CriarVeiculoCommandHandler(dbA, new FakeTenantContext(TenantTeste.EmpresaId))
            .Handle(new CriarVeiculoCommand("ABC1234", "Fiorino", 3), default);

        var listaB = await new ListarVeiculosQueryHandler(dbB, new FakeTenantContext(Guid.NewGuid()))
            .Handle(new ListarVeiculosQuery(), default);

        Assert.Empty(listaB);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~VeiculosHandlerTests`
Expected: FAIL — handlers não existem.

- [ ] **Step 3: Implement the slice**

- Todos os handlers: `_ = tenant.EmpresaIdRequerida("...")`; mutações com `RequerAdminAsync`.
- Construtor no padrão do projeto: `CriarVeiculoCommandHandler(AppDbContext db, ITenantContext tenant, IUsuarioAutenticado? usuarioAutenticado = null)`. As queries só recebem `(AppDbContext db, ITenantContext tenant)`. O teste instancia com os dois primeiros argumentos (o admin é opcional, como em `RegistrarMovimentacaoEstoqueCommandHandler`).
- `Criar`: normaliza placa via `Veiculo.NormalizarPlaca`; se já existe placa na empresa (`db.Veiculos.AnyAsync(v => v.Placa == normalizada)`) → `InvalidOperationException("Já existe um veículo com esta placa.")`; `db.Veiculos.Add`; `SaveChangesAsync`; retorna `Id`.
- `Editar`: `FindAsync` (filtrado); `null` → `false`; valida duplicidade excluindo o próprio id; `Atualizar`; save.
- `Alternar`: `FindAsync`; alterna `Ativo`; save; `false` se não encontrado.
- `Listar`: `Where(v => IncluirInativos || v.Ativo)`, ordena por `Placa`, projeta `VeiculoListItem`.
- Validator: `Placa` `NotEmpty().MaximumLength(10)`; `Modelo` `NotEmpty().MaximumLength(120)`; `MesVencimentoIpva` `InclusiveBetween(1, 12)`; `Ano` `InclusiveBetween(1900, DateTime.Now.Year + 1).When(x => x.Ano.HasValue)`; `Observacao` `MaximumLength(500)`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~VeiculosHandlerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Veiculos/ \
  tests/RevendaApp.UnitTests/Features/Despesas/VeiculosHandlerTests.cs
git commit -m "feat: cadastro de veiculos"
```

---

### Task 4: Slice de tipos de despesa + semeadura de tipos padrão

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/CriarTipoDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/CriarTipoDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/EditarTipoDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/EditarTipoDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/AlternarTipoDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/AlternarTipoDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/ExcluirTipoDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/ExcluirTipoDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/ListarTiposDespesaQuery.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/ListarTiposDespesaQueryHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/TipoDespesaCommandValidator.cs`
- Create: `src/RevendaApp.Web/Common/Despesas/TiposDespesaPadrao.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/TiposDespesaHandlerTests.cs`

**Interfaces:**
- Consumes: `TipoDespesa` (Task 1), `AppDbContext.TiposDespesa` (Task 2), `VinculoDespesa`.
- Produces:
  - `record CriarTipoDespesaCommand(string Nome, VinculoDespesa Vinculo) : ICommand<Guid>`
  - `record EditarTipoDespesaCommand(Guid Id, string Nome, VinculoDespesa Vinculo) : ICommand<bool>`
  - `record AlternarTipoDespesaCommand(Guid Id) : ICommand<bool>`
  - `record ExcluirTipoDespesaCommand(Guid Id) : ICommand<bool>`
  - `record ListarTiposDespesaQuery(bool IncluirInativos = false) : IQuery<IReadOnlyList<TipoDespesaListItem>>`
  - `record TipoDespesaListItem(Guid Id, string Nome, VinculoDespesa Vinculo, bool Ativo, bool Padrao)`
  - `static class TiposDespesaPadrao { static IReadOnlyList<(string Nome, VinculoDespesa Vinculo)> Todos { get; } }`

- [ ] **Step 1: Write the failing test**

```csharp
public class TiposDespesaHandlerTests
{
    [Fact]
    public async Task Nome_duplicado_case_insensitive_lanca()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Combustível", VinculoDespesa.Veiculo), default);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CriarTipoDespesaCommandHandler(db, tenant)
                .Handle(new CriarTipoDespesaCommand("combustivel", VinculoDespesa.Veiculo), default));
    }

    [Fact]
    public async Task Nao_exclui_tipo_em_uso()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Vale", VinculoDespesa.Funcionario), default);
        db.Despesas.Add(new Despesa("Vale de dezembro", tipoId, 200m, new DateOnly(2026, 12, 20)));
        await db.SaveChangesAsync();

        var excluiu = await new ExcluirTipoDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirTipoDespesaCommand(tipoId), default);

        Assert.False(excluiu);
        Assert.NotNull(await db.TiposDespesa.FindAsync(tipoId));
    }

    [Fact]
    public void Tipos_padrao_cobrem_os_vinculos_do_spec()
    {
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Veiculo);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Funcionario);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Produto);
        Assert.Contains(TiposDespesaPadrao.Todos, t => t.Vinculo == VinculoDespesa.Nenhum);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~TiposDespesaHandlerTests`
Expected: FAIL.

- [ ] **Step 3: Implement the slice**

- `TiposDespesaPadrao.Todos`: os 10 pares do spec (Conta de luz/Água/Internet/Telefone da loja/Outras despesas → `Nenhum`; Combustível/Manutenção de veículo/IPVA → `Veiculo`; Vale para funcionário → `Funcionario`; Compra de estoque → `Produto`).
- `Criar`: normaliza via `TipoDespesa`; duplicidade por `NomeNormalizado` na empresa → `InvalidOperationException`; `Padrao = false`; save.
- `Editar`: `FindAsync`; duplicidade excluindo o próprio; `Atualizar`; save.
- `Alternar`: alterna `Ativo`.
- `Excluir`: `FindAsync`; `null` → `false`; `Padrao` → `false`; existe despesa não excluída com esse tipo (`db.Despesas.AnyAsync(d => d.TipoDespesaId == id && d.ExcluidaEm == null)`) → `false`; senão `db.TiposDespesa.Remove`; save; `true`.
- `Listar`: ordena por `Nome`, projeta `TipoDespesaListItem`.
- Validator: `Nome` `NotEmpty().MaximumLength(120)`; `Vinculo` `IsInEnum()`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~TiposDespesaHandlerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/TiposDespesa/ \
  src/RevendaApp.Web/Common/Despesas/TiposDespesaPadrao.cs \
  tests/RevendaApp.UnitTests/Features/Despesas/TiposDespesaHandlerTests.cs
git commit -m "feat: cadastro de tipos de despesa e tipos padrao"
```

---

### Task 5: Slice de funcionários

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/CriarFuncionarioCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/CriarFuncionarioCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/EditarFuncionarioCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/EditarFuncionarioCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/AlternarFuncionarioCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/AlternarFuncionarioCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQuery.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQueryHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionarioCommandValidator.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/FuncionariosHandlerTests.cs`

**Interfaces:**
- Consumes: `Funcionario` (Task 1), `AppDbContext.Funcionarios`, `AppDbContext.Users` (Identity).
- Produces:
  - `record CriarFuncionarioCommand(string Nome, string Cargo, string? Descricao = null, string? Foto = null, Guid? UsuarioId = null) : ICommand<Guid>`
  - `record EditarFuncionarioCommand(Guid Id, string Nome, string Cargo, string? Descricao = null, string? Foto = null, Guid? UsuarioId = null) : ICommand<bool>`
  - `record AlternarFuncionarioCommand(Guid Id) : ICommand<bool>`
  - `record ListarFuncionariosQuery(bool IncluirInativos = false) : IQuery<IReadOnlyList<FuncionarioListItem>>`
  - `record FuncionarioListItem(Guid Id, string Nome, string Cargo, string? Foto, Guid? UsuarioId, string? UsuarioEmail, bool Ativo)`

- [ ] **Step 1: Write the failing test**

```csharp
public class FuncionariosHandlerTests
{
    [Fact]
    public async Task Nao_vincula_usuario_de_outra_empresa()
    {
        const string banco = "funcionarios-isolamento";
        var outraEmpresa = Guid.NewGuid();
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        using var dbOutra = InMemoryDbContextFactory.Create(outraEmpresa, banco);

        var usuarioOutraEmpresa = new ApplicationUser { Id = Guid.NewGuid(), UserName = "x@y.com", Email = "x@y.com", EmpresaId = outraEmpresa };
        dbOutra.Users.Add(usuarioOutraEmpresa);
        await dbOutra.SaveChangesAsync();

        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CriarFuncionarioCommandHandler(db, tenant)
                .Handle(new CriarFuncionarioCommand("Maria", "Motorista", UsuarioId: usuarioOutraEmpresa.Id), default));
    }

    [Fact]
    public async Task Foto_acima_de_500kb_e_recusada_pelo_validador()
    {
        var validator = new FuncionarioCommandValidator();
        var foto = "data:image/png;base64," + new string('A', 700_000);
        var resultado = await validator.ValidateAsync(
            new CriarFuncionarioCommand("Maria", "Motorista", Foto: foto));
        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, e => e.PropertyName == nameof(CriarFuncionarioCommand.Foto));
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~FuncionariosHandlerTests`
Expected: FAIL.

- [ ] **Step 3: Implement the slice**

- `Criar`/`Editar`: se `UsuarioId` informado, valida `db.Users.AnyAsync(u => u.Id == id && u.EmpresaId == tenant.EmpresaIdRequerida(...))`; falha → `InvalidOperationException("Usuário não pertence a esta empresa.")`; também recusa usuário já vinculado a outro funcionário ativo da empresa.
- Construtor: `CriarFuncionarioCommandHandler(AppDbContext db, ITenantContext tenant, IUsuarioAutenticado? usuarioAutenticado = null)`; as demais slices de funcionário seguem o mesmo padrão (queries só com `db` e `tenant`).
- `Listar`: projeta também `UsuarioEmail` via lookup em `db.Users` (tabela não filtrada → filtrar por `EmpresaId` do tenant explicitamente na projeção).
- `Alternar`: alterna `Ativo`.
- Validator: `Nome` `NotEmpty().MaximumLength(150)`; `Cargo` `NotEmpty().MaximumLength(100)`; `Descricao` `MaximumLength(500)`; `Foto` `Must(f => f is null || f.Length <= 700_000).WithMessage("A foto deve ter no máximo ~500KB.")`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~FuncionariosHandlerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Funcionarios/ \
  tests/RevendaApp.UnitTests/Features/Despesas/FuncionariosHandlerTests.cs
git commit -m "feat: cadastro de funcionarios"
```

---

### Task 6: Slice de despesas — lançar, editar, pagar, reabrir, excluir e listar

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/RegistrarDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/RegistrarDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/RegistrarDespesaCommandValidator.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/EditarDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/EditarDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Pagar/PagarDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Pagar/PagarDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Pagar/ReabrirDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Pagar/ReabrirDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Excluir/ExcluirDespesaCommand.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Excluir/ExcluirDespesaCommandHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Listar/ListarDespesasQuery.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Listar/ListarDespesasQueryHandler.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Listar/ObterResumoDespesasQuery.cs`
- Create: `src/RevendaApp.Web/Features/Despesas/Listar/ObterResumoDespesasQueryHandler.cs`
- Create: `src/RevendaApp.Web/Common/Despesas/VinculoDespesaHelper.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/DespesasHandlerTests.cs`

**Interfaces:**
- Consumes: `Despesa`, `TipoDespesa`, `Veiculo`, `Funcionario`, `Produto` (Tasks 1-5).
- Produces:
  - `record RegistrarDespesaCommand(string Descricao, Guid TipoDespesaId, decimal Valor, DateOnly DataVencimento, DateOnly? DataPagamento = null, Guid? VeiculoId = null, Guid? FuncionarioId = null, Guid? ProdutoId = null, string? Observacao = null) : ICommand<Guid>`
  - `record EditarDespesaCommand(Guid Id, string Descricao, Guid TipoDespesaId, decimal Valor, DateOnly DataVencimento, Guid? VeiculoId = null, Guid? FuncionarioId = null, Guid? ProdutoId = null, string? Observacao = null) : ICommand<bool>`
  - `record PagarDespesaCommand(Guid Id, DateOnly DataPagamento) : ICommand<bool>`
  - `record ReabrirDespesaCommand(Guid Id) : ICommand<bool>`
  - `record ExcluirDespesaCommand(Guid Id) : ICommand<bool>`
  - `record FiltroDespesas(StatusDespesa? Status = null, Guid? TipoDespesaId = null, DateOnly? De = null, DateOnly? Ate = null)`
  - `record ListarDespesasQuery(FiltroDespesas Filtro) : IQuery<IReadOnlyList<DespesaListItem>>`
  - `record ObterResumoDespesasQuery(FiltroDespesas Filtro) : IQuery<ResumoDespesas>`
  - `record DespesaListItem(Guid Id, string Descricao, string TipoNome, VinculoDespesa Vinculo, string? VinculoDescricao, decimal Valor, DateOnly DataVencimento, DateOnly? DataPagamento, StatusDespesa Status, string QuemLancouNome, string? Observacao)`
  - `record ResumoDespesas(decimal EmAberto, decimal Atrasadas, decimal Pagas)`
  - `static class VinculoDespesaHelper { static bool Compatível(VinculoDespesa vinculo, Guid? veiculoId, Guid? funcionarioId, Guid? produtoId); static string Rotulo(VinculoDespesa vinculo) }`

- [ ] **Step 1: Write the failing test**

```csharp
public class DespesasHandlerTests
{
    private static async Task<(Guid TipoId, AppDbContext Db, FakeTenantContext Tenant)> PrepararAsync(string banco)
    {
        var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId, banco);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var tipoId = await new CriarTipoDespesaCommandHandler(db, tenant)
            .Handle(new CriarTipoDespesaCommand("Combustível", VinculoDespesa.Veiculo), default);
        return (tipoId, db, tenant);
    }

    [Fact]
    public async Task Nao_grava_despesa_vinculada_a_veiculo_de_outra_empresa()
    {
        const string banco = "despesa-vinculo-cruzado";
        var outra = Guid.NewGuid();
        using var dbOutra = InMemoryDbContextFactory.Create(outra, banco);
        var veiculoOutra = new Veiculo("XYZ9999", "Saveiro", 5);
        dbOutra.Veiculos.Add(veiculoOutra);
        await dbOutra.SaveChangesAsync();

        var (tipoId, db, tenant) = await PrepararAsync(banco);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m,
                    new DateOnly(2026, 12, 10), VeiculoId: veiculoOutra.Id), default));
        Assert.Empty(db.Despesas);
    }

    [Fact]
    public async Task Vinculo_incompativel_com_o_tipo_e_recusado()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-vinculo-incompativel");
        var funcionario = new Funcionario("Maria", "Motorista");
        db.Funcionarios.Add(funcionario);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarDespesaCommandHandler(db, tenant)
                .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m,
                    new DateOnly(2026, 12, 10), FuncionarioId: funcionario.Id), default));
    }

    [Fact]
    public async Task Pagar_e_reabrir_mudam_o_status_e_o_resumo()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-pagar");
        var id = await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m, new DateOnly(2026, 12, 10)), default);

        await new PagarDespesaCommandHandler(db, tenant)
            .Handle(new PagarDespesaCommand(id, new DateOnly(2026, 12, 9)), default);

        var despesa = await db.Despesas.FindAsync(id);
        Assert.NotNull(despesa!.DataPagamento);

        await new ReabrirDespesaCommandHandler(db, tenant)
            .Handle(new ReabrirDespesaCommand(id), default);
        Assert.Null((await db.Despesas.FindAsync(id))!.DataPagamento);
    }

    [Fact]
    public async Task Excluir_e_logico_e_some_da_listagem()
    {
        var (tipoId, db, tenant) = await PrepararAsync("despesa-excluir");
        var id = await new RegistrarDespesaCommandHandler(db, tenant)
            .Handle(new RegistrarDespesaCommand("Gasolina", tipoId, 150m, new DateOnly(2026, 12, 10)), default);

        await new ExcluirDespesaCommandHandler(db, tenant)
            .Handle(new ExcluirDespesaCommand(id), default);

        var lista = await new ListarDespesasQueryHandler(db, tenant)
            .Handle(new ListarDespesasQuery(new FiltroDespesas()), default);
        Assert.Empty(lista);
        Assert.NotNull((await db.Despesas.FindAsync(id))!.ExcluidaEm);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DespesasHandlerTests`
Expected: FAIL.

- [ ] **Step 3: Implement the slice**

- `Registrar`/`Editar`: `EmpresaIdRequerida` + `RequerAdminAsync`; carrega `TipoDespesa` pelo DbSet filtrado (`null` → `InvalidOperationException("Tipo de despesa não encontrado.")`); valida vínculo com `VinculoDespesaHelper.Compatível` (exatamente um FK preenchido quando o tipo exige, nenhum quando `Nenhum`) → `InvalidOperationException`; valida cada FK informado com `db.Veiculos/Funcionarios/Produtos.AnyAsync(...)` (DbSet filtrado → id de outra empresa falha); `UsuarioAtual.ObterAsync` para `QuemLancou*`; `db.Despesas.Add`; save.
- `Pagar`/`Reabrir`/`Excluir`: `FindAsync`; `null` → `false`; chamam os métodos de domínio; save.
- `Listar`: `AsNoTracking`, filtra `ExcluidaEm == null`, aplica `Status` (calculado com hoje), `TipoDespesaId`, `De/Ate` sobre `DataPagamento` quando `Status == Paga`, senão sobre `DataVencimento`; inclui `TipoDespesa` e os nomes de vínculo (projeção com `Include`); ordena por `DataVencimento`; projeta `DespesaListItem` com `Status` calculado.
- `ObterResumo`: mesma base, agrupa por status; `Pagas` soma só `DataPagamento` no intervalo `De/Ate` (quando informado).
- `VinculoDespesaHelper.Compatível`: `Nenhum` exige os três nulos; `Veiculo` exige só `veiculoId`; `Funcionario` só `funcionarioId`; `Produto` só `produtoId`.
- Validator: `Descricao` `NotEmpty().MaximumLength(300)`; `Valor` `GreaterThan(0)`; `TipoDespesaId` `NotEmpty()`; `Observacao` `MaximumLength(500)`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DespesasHandlerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Lancar/ src/RevendaApp.Web/Features/Despesas/Pagar/ \
  src/RevendaApp.Web/Features/Despesas/Excluir/ src/RevendaApp.Web/Features/Despesas/Listar/ \
  src/RevendaApp.Web/Common/Despesas/VinculoDespesaHelper.cs \
  tests/RevendaApp.UnitTests/Features/Despesas/DespesasHandlerTests.cs
git commit -m "feat: lancamento, pagamento e listagem de despesas"
```

---

### Task 7: Atalho "lançar despesa" na movimentação de estoque

**Files:**
- Modify: `src/RevendaApp.Web/Features/Estoque/Movimentar/RegistrarMovimentacaoEstoqueCommand.cs`
- Modify: `src/RevendaApp.Web/Features/Estoque/Movimentar/RegistrarMovimentacaoEstoqueCommandValidator.cs`
- Modify: `src/RevendaApp.Web/Features/Estoque/Movimentar/RegistrarMovimentacaoEstoqueCommandHandler.cs`
- Modify: `src/RevendaApp.Web/Features/Estoque/Listar/MovimentarEstoqueDialog.razor`
- Test: `tests/RevendaApp.UnitTests/Features/Estoque/MovimentacaoComDespesaTests.cs`

**Interfaces:**
- Consumes: `RegistrarDespesaCommandHandler` não é usado diretamente — o handler cria a `Despesa` no mesmo contexto; `TipoDespesa` de vínculo `Produto`; `AppDbContext.TiposDespesa`/`.Despesas`.
- Produces: `RegistrarMovimentacaoEstoqueCommand(Guid ProdutoId, TipoMovimentacaoEstoque Tipo, int Quantidade, string? Motivo, decimal? ValorDespesa = null, DateOnly? DataVencimentoDespesa = null, bool DespesaPagaNoAto = true)`.

- [ ] **Step 1: Write the failing test**

```csharp
public class MovimentacaoComDespesaTests
{
    [Fact]
    public async Task Entrada_com_despesa_cria_despesa_paga_no_mesmo_save()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        db.TiposDespesa.Add(new TipoDespesa("Compra de estoque", VinculoDespesa.Produto, padrao: true));
        await db.SaveChangesAsync();

        await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
            .Handle(new RegistrarMovimentacaoEstoqueCommand(produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m), default);

        var despesa = Assert.Single(db.Despesas);
        Assert.Equal(produto.Id, despesa.ProdutoId);
        Assert.Equal(600m, despesa.Valor);
        Assert.True(despesa.EstaPaga);
        Assert.Equal(10, (await db.Produtos.FindAsync(produto.Id))!.QuantidadeEstoque);
    }

    [Fact]
    public async Task Entrada_com_despesa_em_aberto_exige_vencimento()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        db.TiposDespesa.Add(new TipoDespesa("Compra de estoque", VinculoDespesa.Produto, padrao: true));
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(produto.Id, TipoMovimentacaoEstoque.Entrada, 10, "Compra", ValorDespesa: 600m, DespesaPagaNoAto: false), default));
    }

    [Fact]
    public async Task Saida_com_valor_de_despesa_e_recusada()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
        var produto = new Produto("Botijão", TipoProduto.Gas, 100m, 60m, 80m);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new RegistrarMovimentacaoEstoqueCommandHandler(db, tenant)
                .Handle(new RegistrarMovimentacaoEstoqueCommand(produto.Id, TipoMovimentacaoEstoque.Saida, 1, "Perda", ValorDespesa: 10m), default));
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~MovimentacaoComDespesaTests`
Expected: FAIL — parâmetros não existem.

- [ ] **Step 3: Implement**

- Comando: adicione os três parâmetros opcionais (assinatura em `Interfaces`).
- Handler: antes do save final, se `ValorDespesa is not null`:
  - `Tipo != Entrada` → `InvalidOperationException("Só é possível lançar despesa em entrada de estoque.")`;
  - `ValorDespesa <= 0` → `InvalidOperationException("O valor da despesa deve ser maior que zero.")`;
  - tipo = `db.TiposDespesa.FirstOrDefaultAsync(t => t.Vinculo == VinculoDespesa.Produto && t.Ativo)`; `null` → `InvalidOperationException("Crie um tipo de despesa de compra de estoque.")`;
  - `DataVencimentoDespesa` nula e `!DespesaPagaNoAto` → `InvalidOperationException("Informe o vencimento da despesa.")`;
  - cria `Despesa` com `Descricao = $"Compra de {Quantidade} {produto.Nome}"`, `DataPagamento = DespesaPagaNoAto ? hoje : null`, `DataVencimento = DataVencimentoDespesa ?? hoje`, `ProdutoId = produto.Id`, `QuemLancou*` de `UsuarioAtual.ObterAsync`; `db.Despesas.Add(...)` — **antes** do `SaveChangesAsync` único que já existe (não adicione um save extra).
- Validator: `ValorDespesa` `GreaterThan(0).When(x => x.ValorDespesa.HasValue)`; `Tipo` deve ser `Entrada` quando `ValorDespesa` tem valor (mensagem "Só é possível lançar despesa em entrada de estoque.").
- Dialog: `MudCheckBox` "Lançar despesa desta compra" visível só quando `_tipo == Entrada`; marcado revela `MudNumericField<decimal>` "Valor" e `MudDatePicker` "Vencimento", mais `MudCheckBox` "Já está paga (à vista)" default `true`; envia os parâmetros ao comando.

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~MovimentacaoComDespesaTests`
Expected: PASS. Rode também `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~Estoque` para garantir que o fluxo antigo segue verde.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Estoque/Movimentar/ \
  src/RevendaApp.Web/Features/Estoque/Listar/MovimentarEstoqueDialog.razor \
  tests/RevendaApp.UnitTests/Features/Estoque/MovimentacaoComDespesaTests.cs
git commit -m "feat: lancar despesa na movimentacao de estoque"
```

---

### Task 8: Dashboard — despesas e lucro líquido

**Files:**
- Modify: `src/RevendaApp.Web/Features/Home/ObterDashboardQuery.cs`
- Modify: `src/RevendaApp.Web/Features/Home/ObterDashboardQueryHandler.cs`
- Modify: `src/RevendaApp.Web/Features/Home/Dashboard.razor`
- Create: `src/RevendaApp.Web/Common/DespesasAtualizadasNotifier.cs`
- Modify: `src/RevendaApp.Web/Program.cs` (registrar o notifier)
- Modify: `src/RevendaApp.Web/Features/Despesas/*` handlers (chamar o notifier após mutação)
- Test: `tests/RevendaApp.UnitTests/Features/Home/DashboardDespesasTests.cs`

**Interfaces:**
- Consumes: `AppDbContext.Despesas`, `StatusDespesaHelper`.
- Produces:
  - `DashboardResult` ganha: `decimal DespesasPagasNoPeriodo, decimal DespesasEmAbertoTotal, int DespesasAtrasadasQuantidade, decimal DespesasAtrasadasTotal, int DespesasAVencerQuantidade, decimal DespesasAVencerTotal, decimal LucroLiquido`
  - `DespesasAtualizadasNotifier` com `Task NotificarDespesaAtualizada()` e `IDisposable Subscribe(Func<Task>)`.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Despesa_paga_fora_do_periodo_nao_altera_o_lucro_liquido()
{
    using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
    var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
    var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

    db.TiposDespesa.Add(new TipoDespesa("Luz", VinculoDespesa.Nenhum));
    await db.SaveChangesAsync();
    var tipoId = (await db.TiposDespesa.FirstAsync()).Id;

    db.Despesas.Add(new Despesa("Luz do mês passado", tipoId, 300m,
        hoje.AddDays(-40), dataPagamento: hoje.AddDays(-40)));
    await db.SaveChangesAsync();

    var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System)
        .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

    Assert.Equal(0m, resultado.DespesasPagasNoPeriodo);
    Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
}

[Fact]
public async Task Despesa_vencida_entra_em_atrasadas_e_nao_no_liquido()
{
    using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
    var tenant = new FakeTenantContext(TenantTeste.EmpresaId);
    var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

    db.TiposDespesa.Add(new TipoDespesa("Luz", VinculoDespesa.Nenhum));
    await db.SaveChangesAsync();
    var tipoId = (await db.TiposDespesa.FirstAsync()).Id;

    db.Despesas.Add(new Despesa("Luz vencida", tipoId, 250m, hoje.AddDays(-5)));
    await db.SaveChangesAsync();

    var resultado = await new ObterDashboardQueryHandler(db, tenant, TimeProvider.System)
        .Handle(new ObterDashboardQuery(PeriodoDashboard.Hoje), default);

    Assert.Equal(1, resultado.DespesasAtrasadasQuantidade);
    Assert.Equal(250m, resultado.DespesasAtrasadasTotal);
    Assert.Equal(resultado.LucroTotal, resultado.LucroLiquido);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DashboardDespesasTests`
Expected: FAIL — propriedades não existem.

- [ ] **Step 3: Implement**

- `ObterDashboardQueryHandler`: carrega despesas não excluídas com `AsNoTracking`; `DespesasPagasNoPeriodo` = soma de `Valor` com `DataPagamento` dentro do período do dashboard (convertido para o dia civil de Brasília); `DespesasEmAbertoTotal` = soma das não pagas; atrasadas = não pagas com `DataVencimento < hoje`; a vencer = não pagas com `DataVencimento` entre hoje e hoje+7; `LucroLiquido = LucroTotal - DespesasPagasNoPeriodo`.
- O "hoje" do dashboard vem do `TimeProvider` já injetado (`timeProvider.GetUtcNow().UtcDateTime` → `BrasilTimeZone.ParaBrasilia` → `DateOnly`), não de `DateTime.UtcNow` direto — os testes passam `TimeProvider.System`.
- `DespesasAtualizadasNotifier`: cópia estrutural de `VendasAtualizadasNotifier` (evento + `Subscribe` + `Unsubscriber`).
- `Program.cs`: `builder.Services.AddScoped<DespesasAtualizadasNotifier>();` junto ao de vendas.
- Handlers de mutação de despesa (Task 6) recebem `DespesasAtualizadasNotifier? notifier = null` e chamam `await notifier.NotificarDespesaAtualizada()` após o save.
- `Dashboard.razor`: card "Lucro de vendas" (renomeia o atual) + card "Lucro líquido" com subtítulo `Vendas {LucroTotal:C} − despesas pagas {DespesasPagasNoPeriodo:C}`; cards "Despesas atrasadas" e "A vencer (7 dias)" com quantidade e total; assina `DespesasAtualizadasNotifier` no `OnInitializedAsync` e descarta no `Dispose`.

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~Dashboard`
Expected: PASS (novos e os existentes de dashboard).

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Home/ src/RevendaApp.Web/Common/DespesasAtualizadasNotifier.cs \
  src/RevendaApp.Web/Program.cs src/RevendaApp.Web/Features/Despesas/ \
  tests/RevendaApp.UnitTests/Features/Home/DashboardDespesasTests.cs
git commit -m "feat: despesas e lucro liquido no dashboard"
```

---

### Task 9: Relatório de despesas com período livre

**Files:**
- Create: `src/RevendaApp.Web/Features/Relatorios/Despesas/ObterRelatorioDespesasQuery.cs`
- Create: `src/RevendaApp.Web/Features/Relatorios/Despesas/ObterRelatorioDespesasQueryHandler.cs`
- Create: `src/RevendaApp.Web/Features/Relatorios/Despesas/RelatorioDespesas.razor`
- Modify: `src/RevendaApp.Web/Features/Relatorios/Home/RelatoriosHome.razor` (novo card)
- Test: `tests/RevendaApp.UnitTests/Features/Relatorios/RelatorioDespesasQueryHandlerTests.cs`

**Interfaces:**
- Consumes: `AppDbContext.Despesas`, `StatusDespesaHelper`, `VendaLucro` (para o lucro de vendas do resumo).
- Produces:
  - `record ObterRelatorioDespesasQuery(DateOnly De, DateOnly Ate, Guid? TipoDespesaId = null, Guid? VeiculoId = null, Guid? FuncionarioId = null, Guid? ProdutoId = null, Guid? QuemLancouUsuarioId = null, StatusDespesa? Status = null) : IQuery<RelatorioDespesasResult>`
  - `record RelatorioDespesasResult(decimal TotalGeral, int Quantidade, IReadOnlyList<DespesaPorTipo>, IReadOnlyList<DespesaPorVinculo>, IReadOnlyList<DespesaPorStatus>, IReadOnlyList<DespesaDetalheLinha>, decimal LucroVendasReconhecido, decimal LucroLiquido)`
  - `record DespesaPorTipo(string Tipo, int Quantidade, decimal Total)`
  - `record DespesaPorVinculo(string Vinculo, string Descricao, int Quantidade, decimal Total)`
  - `record DespesaPorStatus(StatusDespesa Status, int Quantidade, decimal Total)`
  - `record DespesaDetalheLinha(Guid Id, DateOnly DataReferencia, string Descricao, string Tipo, string? Vinculo, decimal Valor, StatusDespesa Status, string QuemLancou)`

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Relatorio_filtra_por_funcionario_e_periodo_de_pagamento()
{
    using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
    var tenant = new FakeTenantContext(TenantTeste.EmpresaId);

    db.TiposDespesa.Add(new TipoDespesa("Vale", VinculoDespesa.Funcionario));
    var funcionaria = new Funcionario("Ana", "Atendente");
    db.Funcionarios.Add(funcionaria);
    await db.SaveChangesAsync();
    var tipoId = (await db.TiposDespesa.FirstAsync()).Id;

    db.Despesas.Add(new Despesa("Vale dezembro", tipoId, 200m, new DateOnly(2026, 12, 5),
        dataPagamento: new DateOnly(2026, 12, 6), funcionarioId: funcionaria.Id));
    db.Despesas.Add(new Despesa("Vale novembro", tipoId, 100m, new DateOnly(2026, 11, 5),
        dataPagamento: new DateOnly(2026, 11, 6), funcionarioId: funcionaria.Id));
    await db.SaveChangesAsync();

    var resultado = await new ObterRelatorioDespesasQueryHandler(db, tenant).Handle(
        new ObterRelatorioDespesasQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31),
            FuncionarioId: funcionaria.Id), default);

    Assert.Equal(200m, resultado.TotalGeral);
    Assert.Equal(1, resultado.Quantidade);
    Assert.Contains(resultado.PorVinculo, v => v.Total == 200m);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~RelatorioDespesasQueryHandlerTests`
Expected: FAIL.

- [ ] **Step 3: Implement**

- Handler: `EmpresaIdRequerida`; base = despesas não excluídas. Regra de período: quando `Status == Paga` (ou nulo, para as pagas), filtra `DataPagamento` em `[De, Ate]`; quando `Status` é `EmAberto`/`Atrasada`, filtra `DataVencimento` em `[De, Ate]`. Demais filtros por igualdade. Agrega por tipo, por vínculo (rótulo = veículo/funcionário/produto carregado) e por status. `LucroVendasReconhecido` = `VendaLucro.Reconhecido` das vendas não excluídas com `DataHora` no período; `LucroLiquido = LucroVendasReconhecido - TotalGeral`.
- `RelatorioDespesas.razor`: página `/relatorios/despesas`, `ApenasEmpresa`, `InteractiveServer`; filtros de período (De/Ate), tipo, veículo, funcionário, produto, quem lançou e status; blocos por tipo/vínculo/status + tabela detalhada + rodapé com lucro de vendas, despesas e lucro líquido.
- `RelatoriosHome.razor`: adicionar `("Despesas", "Custos por tipo, vínculo e período; lucro líquido do período.", "/relatorios/despesas")`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~RelatorioDespesasQueryHandlerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Relatorios/Despesas/ \
  src/RevendaApp.Web/Features/Relatorios/Home/RelatoriosHome.razor \
  tests/RevendaApp.UnitTests/Features/Relatorios/RelatorioDespesasQueryHandlerTests.cs
git commit -m "feat: relatorio de despesas"
```

---

### Task 10: Página `/despesas` e navegação

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/Despesas.razor`
- Create: `src/RevendaApp.Web/Features/Despesas/Lancar/DespesaDialog.razor`
- Create: `src/RevendaApp.Web/Features/Despesas/Pagar/PagarDespesaDialog.razor`
- Modify: `src/RevendaApp.Web/Components/Layout/MainLayout.razor` (botão Despesas)
- Test: `tests/RevendaApp.UnitTests/Components/DespesasPaginaTests.cs`

**Interfaces:**
- Consumes: comandos/queries das Tasks 4, 6; `IUsuarioAutenticado.EhAdministradorAsync`; `DespesasAtualizadasNotifier`.
- Produces: rota `/despesas`.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Vendedor_ve_os_botoes_de_mutacao_desabilitados()
{
    // bUnit: renderizar Despesas com ISender devolvendo listas vazias e
    // IUsuarioAutenticado.EhAdministradorAsync => false.
    // Assert: existe botão "Nova despesa" com Disabled == true.
    // Assert: o tooltip "Apenas administradores" está presente.
}
```

Escreva o teste completo no padrão de `ConfiguracoesAbasTests` (bUnit + `ISender` fake).

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DespesasPaginaTests`
Expected: FAIL.

- [ ] **Step 3: Implement**

- `Despesas.razor`: `@page "/despesas"`, `[Authorize(Policy = Politicas.ApenasEmpresa)]`, `@rendermode InteractiveServer`; KPIs (`ObterResumoDespesasQuery`), filtros (status, período com default mês atual, tipo), tabela (`ListarDespesasQuery`), ações Nova/Editar/Pagar/Excluir. Botões visíveis e `Disabled="!_ehAdministrador"` dentro de `MudTooltip Text="Apenas administradores" Disabled="_ehAdministrador"`; `_ehAdministrador = await UsuarioAutenticado.EhAdministradorAsync()` no `OnInitializedAsync`. Após mutação: `await DespesasNotifier.NotificarDespesaAtualizada()` e recarregar.
- `DespesaDialog.razor`: tipo primeiro; ao escolher o tipo, exibe só o seletor de vínculo compatível (veículo/funcionário/produto) ou nenhum; vencimento obrigatório; pagamento opcional; envia `RegistrarDespesaCommand`/`EditarDespesaCommand`.
- `PagarDespesaDialog.razor`: `MudDatePicker` com default hoje; envia `PagarDespesaCommand`.
- `MainLayout.razor`: `<MudButton Href="/despesas" StartIcon="@Icons.Material.Filled.ReceiptLong">Despesas</MudButton>` entre Estoque e Relatórios.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~DespesasPaginaTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Despesas.razor \
  src/RevendaApp.Web/Features/Despesas/Lancar/DespesaDialog.razor \
  src/RevendaApp.Web/Features/Despesas/Pagar/PagarDespesaDialog.razor \
  src/RevendaApp.Web/Components/Layout/MainLayout.razor \
  tests/RevendaApp.UnitTests/Components/DespesasPaginaTests.cs
git commit -m "feat: pagina de despesas"
```

---

### Task 11: Abas de Configurações (Veículos, Funcionários, Tipos)

**Files:**
- Create: `src/RevendaApp.Web/Features/Despesas/Veiculos/VeiculosTab.razor`
- Create: `src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionariosTab.razor`
- Create: `src/RevendaApp.Web/Features/Despesas/TiposDespesa/TiposDespesaTab.razor`
- Create: dialogs de criação/edição de cada aba
- Modify: `src/RevendaApp.Web/Features/Usuarios/Configuracoes.razor` (3 abas novas)
- Modify: `tests/RevendaApp.UnitTests/Components/ConfiguracoesAbasTests.cs`

**Interfaces:**
- Consumes: slices das Tasks 3-5.
- Produces: ordem de abas `Minha Empresa`, `Veículos`, `Funcionários`, `Tipos de Despesa`, `Usuários`, `Vendas`.

- [ ] **Step 1: Update the failing test**

Substitua a asserção de ordem por:

```csharp
var textos = cut.FindComponents<MudTabPanel>().Select(p => p.Instance.Text).ToList();
Assert.Equal(
    ["Minha Empresa", "Veículos", "Funcionários", "Tipos de Despesa", "Usuários", "Vendas"],
    textos);
```

O `SenderDeConfiguracoes` do teste passa a responder também `ListarVeiculosQuery`, `ListarFuncionariosQuery` e `ListarTiposDespesaQuery` com listas vazias.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~ConfiguracoesAbasTests`
Expected: FAIL — abas novas ausentes.

- [ ] **Step 3: Implement**

- Três abas com tabela, botão "Novo", editar e ativar/inativar; exclusão só em tipos (bloqueada quando o handler retorna `false`, com snackbar explicando).
- Funcionários: upload de foto via `InputFile` convertendo para data-uri base64 (mesmo padrão do logo em `ConfigEmpresaTab.razor`).
- `Configuracoes.razor`: inserir as três `MudTabPanel` na posição definida.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.UnitTests --filter FullyQualifiedName~ConfiguracoesAbasTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Veiculos/VeiculosTab.razor \
  src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionariosTab.razor \
  src/RevendaApp.Web/Features/Despesas/TiposDespesa/TiposDespesaTab.razor \
  src/RevendaApp.Web/Features/Usuarios/Configuracoes.razor \
  tests/RevendaApp.UnitTests/Components/ConfiguracoesAbasTests.cs
git commit -m "feat: abas de veiculos funcionarios e tipos em configuracoes"
```

---

### Task 12: Seed de demonstração e semeadura de tipos por empresa

**Files:**
- Modify: `src/RevendaApp.Web/Features/Seed/SeedDemoData.cs`
- Modify: `src/RevendaApp.Web/Features/Auth/SeedData.cs` (semear tipos ao criar empresa)
- Create: `src/RevendaApp.Web/Features/Despesas/Seed/SemearTiposDespesaPadrao.cs`
- Test: `tests/RevendaApp.IntegrationTests/SeedDataFeatureTests.cs` (acrescentar casos)

**Interfaces:**
- Consumes: `TiposDespesaPadrao`, `AppDbContext`.
- Produces: `static class SemearTiposDespesaPadrao { public static Task ExecutarAsync(AppDbContext db, CancellationToken cancellationToken = default); }` — opera sobre o `AppDbContext` já filtrado pelo tenant (o handler/seed usa um contexto tenant-bound), então não recebe `empresaId`.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Semear_tipos_padrao_e_idempotente_por_empresa()
{
    await using var db = fixture.CreateDbContext();
    await SemearTiposDespesaPadrao.ExecutarAsync(db);
    var primeira = await db.TiposDespesa.CountAsync();
    await SemearTiposDespesaPadrao.ExecutarAsync(db);
    Assert.Equal(primeira, await db.TiposDespesa.CountAsync());
    Assert.Equal(TiposDespesaPadrao.Todos.Count, primeira);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/RevendaApp.IntegrationTests --filter FullyQualifiedName~Semear_tipos_padrao`
Expected: FAIL (tipo não existe). *Requer Docker/Aspire.*

- [ ] **Step 3: Implement**

- `SemearTiposDespesaPadrao`: se a empresa já tem qualquer `TipoDespesa`, retorna; senão cria os 10 com `Padrao = true`; `SaveChangesAsync`.
- `SeedData` (bootstrap): após criar/garantir a empresa, chama a rotina.
- `SeedDemoData`: cria 1 veículo, 1 funcionário, 1 tipo extra, 3 despesas (uma paga, uma em aberto futura, uma atrasada) e uma compra de estoque com despesa paga vinculada a produto; guard idempotente por empresa.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/RevendaApp.IntegrationTests --filter FullyQualifiedName~Seed`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Seed/SeedDemoData.cs src/RevendaApp.Web/Features/Auth/SeedData.cs \
  src/RevendaApp.Web/Features/Despesas/Seed/SemearTiposDespesaPadrao.cs \
  tests/RevendaApp.IntegrationTests/SeedDataFeatureTests.cs
git commit -m "feat: seed de despesas e tipos padrao por empresa"
```

---

### Task 13: Testes de integração — isolamento, dashboard, relatório e estoque

**Files:**
- Modify: `tests/RevendaApp.IntegrationTests/TenancyIsolationTests.cs`
- Create: `tests/RevendaApp.IntegrationTests/DespesasFeatureTests.cs`
- Create: `tests/RevendaApp.IntegrationTests/RelatorioDespesasIntegrationTests.cs`

**Interfaces:**
- Consumes: todos os handlers das Tasks 3-9; `DatabaseFixture`, `EmpresaTestHelper`.
- Produces: cobertura de isolamento e de fluxo ponta a ponta.

- [ ] **Step 1: Write the failing tests**

Casos obrigatórios:
- Empresa A **não lista** veículo/funcionário/tipo/despesa de B (com controle positivo em A).
- Empresa A **não paga nem exclui** despesa de B (`PagarDespesaCommand`/`ExcluirDespesaCommand` devolvem `false`).
- Empresa A **não vincula** veículo/funcionário/produto/tipo de B ao lançar despesa (exceção).
- Dashboard: despesa paga hoje reduz o líquido; paga no mês passado não.
- Relatório: filtros por tipo/veículo/funcionário/produto/quem lançou/status e período.
- Estoque: entrada com despesa em aberto aparece no relatório como não paga.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/RevendaApp.IntegrationTests --filter "FullyQualifiedName~DespesasFeatureTests|FullyQualifiedName~RelatorioDespesasIntegrationTests|FullyQualifiedName~TenancyIsolationTests"`
Expected: FAIL. *Requer Docker/Aspire.*

- [ ] **Step 3: Implement the tests**

Seguir o padrão de `TenancyIsolationTests` (empresas via `CreateDbContextCentral`, dados via `CreateDbContext(empresaId)`, `ResetDatabaseAsync` no `InitializeAsync`). Cada assert de ausência vem com controle positivo na própria empresa.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/RevendaApp.IntegrationTests --filter "FullyQualifiedName~DespesasFeatureTests|FullyQualifiedName~RelatorioDespesasIntegrationTests|FullyQualifiedName~TenancyIsolationTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tests/RevendaApp.IntegrationTests/TenancyIsolationTests.cs \
  tests/RevendaApp.IntegrationTests/DespesasFeatureTests.cs \
  tests/RevendaApp.IntegrationTests/RelatorioDespesasIntegrationTests.cs
git commit -m "test: isolamento e fluxo de despesas em integracao"
```

---

### Task 14: Documentação e verificação final

**Files:**
- Modify: `AGENTS.md` (seção de funcionalidades + lista de entidades filtradas + helpers)

**Interfaces:**
- Consumes: tudo.
- Produces: documentação atualizada.

- [ ] **Step 1: Update AGENTS.md**

- Lista de entidades com filtro global: 10 → 14.
- Nova seção "Despesas" com rotas, vínculos, regra de lucro líquido e atalho do estoque.
- Tabela de helpers: `StatusDespesaHelper`, `VinculoDespesaHelper`, `DespesasAtualizadasNotifier`, `TiposDespesaPadrao`.

- [ ] **Step 2: Run the full verification**

Run: `dotnet build --nologo -v q`
Expected: 0 erros.

Run: `dotnet test tests/RevendaApp.UnitTests`
Expected: todos verdes.

Run: `dotnet test tests/RevendaApp.IntegrationTests`
Expected: todos verdes (Docker/Aspire ativos).

Run: `dotnet format RevendaApp.slnx --no-restore --verify-no-changes`
Expected: sem alterações.

- [ ] **Step 3: Commit**

```bash
git add AGENTS.md
git commit -m "docs: documenta o modulo de despesas"
```
# Vendedor por funcionário, turno e relatório por funcionário — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Registrar qual funcionário fez cada venda (seletor na modal de Nova Venda/Edição), totalizar vendas por funcionário no relatório de vendas, e priorizar no seletor quem está no turno atual.

**Architecture:** `Venda` ganha `FuncionarioId` (FK opcional) e `VendedorId` permanece como auditoria do usuário que digitou. `Funcionario` ganha `HoraInicioTurno`/`HoraFimTurno` (`TimeOnly?`) e um helper `TurnoFuncionario` decide se está no turno agora. O relatório de vendas existente ganha filtro por funcionário e um agregado `PorFuncionario`. Tudo segue Vertical Slice: cada caso de uso é um slice em `Features/...`.

**Tech Stack:** .NET 11, C#, Blazor Web App (Interactive Server), MudBlazor, EF Core 11 + PostgreSQL, Mediator (martinothamar), FluentValidation, xUnit v3 (Microsoft.Testing.Platform).

**Spec:** `docs/superpowers/specs/2026-12-09-vendedor-funcionario-turno-design.md`

## Global Constraints

- Multi-tenant: toda entidade de domínio tem `EmpresaId` + filtro global + entrada no interceptor. `Venda`/`Funcionario` já estão na lista travada por `tests/RevendaApp.UnitTests/Tenancy/FiltrosGlobaisTests.cs` — **não alterar** esse teste.
- `ITenantContext.EmpresaIdRequerida(acao)` é a **primeira instrução** de todo handler de domínio.
- Handlers que mutam cadastros/despesas exigem `IUsuarioAutenticado.RequerAdminAsync()`; o fluxo de venda **não** exige (quem já vende continua vendendo).
- Nunca usar `AddNpgsqlDbContext` (pooling); `AppDbContext` é scoped. Não transformar `_empresaId` em campo readonly.
- Não usar `ExecuteUpdate/ExecuteUpdateAsync` em `Produto`/`Cliente` (token `xmin` defasado).
- Testes: xUnit v3 sobre MTP. Rodar classe: `dotnet test --project tests/RevendaApp.UnitTests -- --filter-class <NomeCompleto>`. Nome do tipo é **totalmente qualificado** (`RevendaApp.UnitTests.Tests.X`).
- Formatação obrigatória antes de MR: `dotnet format RevendaApp.slnx --no-restore --verify-no-changes`.
- Nomes de domínio/telas/mensagens em pt-BR; tipos/namespaces em PascalCase.
- Nullable habilitado; sem `null!`.
- Helper `internal` testado por teste unitário via `<InternalsVisibleTo>` (já configurado em `RevendaApp.Web.csproj`).
- Commit por tarefa com Conventional Commits (`feat:`, `test:`, `fix:`), sujeito ≤ 72 caracteres.
- Comandos com timeout: `timeout 300s dotnet test ...`.

## Review Focus

Inputs/condições que o spec implica e que mais provavelmente quebram a experiência do usuário:

1. **Turno cruzando a meia-noite** (18:00→02:00): a 01:00 o funcionário deve contar como "no turno"; um `inicio <= agora && agora < fim` ingênuo o exclui.
2. **Empresa sem funcionário ativo**: a venda deve continuar funcionando (campo opcional, `FuncionarioId` nulo), não travar o operador.
3. **Funcionário de outra empresa** informado no comando: deve falhar como "não encontrado", nunca gravar venda apontando para funcionário alheio.
4. **Vendas históricas sem `FuncionarioId`**: o relatório deve agrupá-las em "Não informado" em vez de omiti-las (o total por funcionário precisa somar o faturamento total).
5. **Funcionário inativo com vendas no período**: precisa continuar aparecendo no relatório (histórico), mesmo não podendo ser escolhido em vendas novas.

---

### Task 1: Domínio — turno no `Funcionario` e helper `TurnoFuncionario`

**Files:**
- Modify: `src/RevendaApp.Domain/Entities/Funcionario.cs`
- Create: `src/RevendaApp.Web/Common/Funcionarios/TurnoFuncionario.cs`
- Test: `tests/RevendaApp.UnitTests/Domain/FuncionarioTests.cs`
- Test: `tests/RevendaApp.UnitTests/Common/TurnoFuncionarioTests.cs`

**Interfaces:**
- Consumes: nada.
- Produces:
  - `Funcionario.HoraInicioTurno` / `Funcionario.HoraFimTurno` (`TimeOnly?`, get públicos)
  - `Funcionario.DefinirTurno(TimeOnly? inicio, TimeOnly? fim)` — ambos ou nenhum; lança `ArgumentException` se só um vier ou se `inicio == fim`
  - `internal static class TurnoFuncionario` em `RevendaApp.Web.Common.Funcionarios` com `public static bool EstaAtivoAgora(TimeOnly? inicio, TimeOnly? fim, TimeOnly agora)`

- [ ] **Step 1: Escrever os testes de domínio que falham**

`tests/RevendaApp.UnitTests/Domain/FuncionarioTests.cs`:

```csharp
using RevendaApp.Domain.Entities;

namespace RevendaApp.UnitTests.Domain;

public class FuncionarioTurnoTests
{
    [Fact]
    public void DefinirTurno_grava_inicio_e_fim()
    {
        var f = new Funcionario("Ana", "Atendente");
        f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(18, 0));
        Assert.Equal(new TimeOnly(8, 0), f.HoraInicioTurno);
        Assert.Equal(new TimeOnly(18, 0), f.HoraFimTurno);
    }

    [Fact]
    public void DefinirTurno_sem_horarios_limpa_o_turno()
    {
        var f = new Funcionario("Ana", "Atendente");
        f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(18, 0));
        f.DefinirTurno(null, null);
        Assert.Null(f.HoraInicioTurno);
        Assert.Null(f.HoraFimTurno);
    }

    [Fact]
    public void DefinirTurno_com_apenas_um_horario_lanca()
    {
        var f = new Funcionario("Ana", "Atendente");
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(new TimeOnly(8, 0), null));
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(null, new TimeOnly(18, 0)));
    }

    [Fact]
    public void DefinirTurno_com_inicio_igual_ao_fim_lanca()
    {
        var f = new Funcionario("Ana", "Atendente");
        Assert.Throws<ArgumentException>(() => f.DefinirTurno(new TimeOnly(8, 0), new TimeOnly(8, 0)));
    }
}
```

`tests/RevendaApp.UnitTests/Common/TurnoFuncionarioTests.cs`:

```csharp
using RevendaApp.Web.Common.Funcionarios;

namespace RevendaApp.UnitTests.Common;

public class TurnoFuncionarioTests
{
    private static readonly TimeOnly Inicio = new(8, 0);
    private static readonly TimeOnly Fim = new(18, 0);

    [Theory]
    [InlineData(8, 0, true)]    // borda de início: dentro
    [InlineData(12, 0, true)]
    [InlineData(17, 59, true)]
    [InlineData(18, 0, false)]  // borda de fim: fora
    [InlineData(7, 59, false)]
    [InlineData(23, 0, false)]
    public void Turno_normal_respeita_intervalo(int h, int m, bool esperado) =>
        Assert.Equal(esperado, TurnoFuncionario.EstaAtivoAgora(Inicio, Fim, new TimeOnly(h, m)));

    // Turno noturno 18:00 -> 02:00 cruza a meia-noite.
    [Theory]
    [InlineData(18, 0, true)]
    [InlineData(23, 30, true)]
    [InlineData(0, 30, true)]
    [InlineData(1, 59, true)]
    [InlineData(2, 0, false)]
    [InlineData(17, 59, false)]
    [InlineData(12, 0, false)]
    public void Turno_noturno_cruza_a_meia_noite(int h, int m, bool esperado) =>
        Assert.Equal(esperado, TurnoFuncionario.EstaAtivoAgora(new TimeOnly(18, 0), new TimeOnly(2, 0), new TimeOnly(h, m)));

    [Fact]
    public void Sem_turno_nao_esta_ativo()
    {
        Assert.False(TurnoFuncionario.EstaAtivoAgora(null, null, new TimeOnly(12, 0)));
        Assert.False(TurnoFuncionario.EstaAtivoAgora(new TimeOnly(8, 0), null, new TimeOnly(12, 0)));
        Assert.False(TurnoFuncionario.EstaAtivoAgora(null, new TimeOnly(18, 0), new TimeOnly(12, 0)));
    }
}
```

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Domain.FuncionarioTurnoTests`
Expected: FAIL de compilação (`DefinirTurno`/`HoraInicioTurno` não existem).

- [ ] **Step 3: Implementar**

Em `Funcionario.cs`, adicionar as propriedades e o método (não alterar `Atualizar`, que não mexe no turno):

```csharp
/// <summary>Início do turno (hora local da empresa), opcional. Sem turno não entra na priorização.</summary>
public TimeOnly? HoraInicioTurno { get; private set; }

/// <summary>Fim do turno, opcional. Pode ser menor que o início (turno cruza a meia-noite).</summary>
public TimeOnly? HoraFimTurno { get; private set; }

/// <summary>Define o turno (ambos os horários) ou o limpa (nenhum). Nunca aceita só um lado.</summary>
public void DefinirTurno(TimeOnly? inicio, TimeOnly? fim)
{
    if (inicio is null != (fim is null))
    {
        throw new ArgumentException("Informe o início e o fim do turno, ou nenhum dos dois.");
    }

    if (inicio == fim)
    {
        throw new ArgumentException("O início e o fim do turno não podem ser iguais.", nameof(fim));
    }

    HoraInicioTurno = inicio;
    HoraFimTurno = fim;
}
```

`TurnoFuncionario.cs`:

```csharp
namespace RevendaApp.Web.Common.Funcionarios;

/// <summary>
/// Regra única de "o funcionário está no turno agora". Suporta turno que cruza a meia-noite
/// (ex.: 18:00 → 02:00). Sem turno definido, nunca está no turno.
/// </summary>
internal static class TurnoFuncionario
{
    public static bool EstaAtivoAgora(TimeOnly? inicio, TimeOnly? fim, TimeOnly agora)
    {
        if (inicio is not { } i || fim is not { } f)
        {
            return false;
        }

        // Turno normal: [inicio, fim). Turno noturno: [inicio, 24h) ∪ [00:00, fim).
        return i < f
            ? agora >= i && agora < f
            : agora >= i || agora < f;
    }
}
```

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Domain.FuncionarioTurnoTests`
Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Common.TurnoFuncionarioTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Domain/Entities/Funcionario.cs src/RevendaApp.Web/Common/Funcionarios/TurnoFuncionario.cs tests/RevendaApp.UnitTests/Domain/FuncionarioTests.cs tests/RevendaApp.UnitTests/Common/TurnoFuncionarioTests.cs
git commit -m "feat: turno do funcionario e regra de turno ativo"
```

---

### Task 2: Domínio — `Venda.FuncionarioId`

**Files:**
- Modify: `src/RevendaApp.Domain/Entities/Venda.cs`
- Test: `tests/RevendaApp.UnitTests/Domain/VendaTests.cs` (adicionar testes)

**Interfaces:**
- Consumes: nada.
- Produces:
  - `Venda.FuncionarioId` (`Guid?`), `Venda.Funcionario` (`Funcionario?`)
  - `Venda.DefinirFuncionario(Guid? funcionarioId)`

- [ ] **Step 1: Escrever os testes que falham**

Adicionar em `tests/RevendaApp.UnitTests/Domain/VendaTests.cs`:

```csharp
[Fact]
public void DefinirFuncionario_grava_o_funcionario()
{
    var venda = new Venda(Guid.NewGuid(), FormaPagamento.Dinheiro);
    var funcionarioId = Guid.NewGuid();

    venda.DefinirFuncionario(funcionarioId);

    Assert.Equal(funcionarioId, venda.FuncionarioId);
}

[Fact]
public void DefinirFuncionario_com_nulo_limpa()
{
    var venda = new Venda(Guid.NewGuid(), FormaPagamento.Dinheiro);
    venda.DefinirFuncionario(Guid.NewGuid());

    venda.DefinirFuncionario(null);

    Assert.Null(venda.FuncionarioId);
}

[Fact]
public void Vendedor_e_funcionario_sao_independentes()
{
    var venda = new Venda(Guid.NewGuid(), FormaPagamento.Dinheiro);
    var usuarioId = Guid.NewGuid();
    var funcionarioId = Guid.NewGuid();

    venda.DefinirVendedor(usuarioId);
    venda.DefinirFuncionario(funcionarioId);

    Assert.Equal(usuarioId, venda.VendedorId);
    Assert.Equal(funcionarioId, venda.FuncionarioId);
}
```

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Domain.VendaTests`
Expected: FAIL de compilação (`FuncionarioId`/`DefinirFuncionario`).

- [ ] **Step 3: Implementar em `Venda.cs`**

Junto a `VendedorId`:

```csharp
/// <summary>Funcionário que fisicamente fez a venda (opcional; distinto do usuário que registrou).</summary>
public Guid? FuncionarioId { get; private set; }

public Funcionario? Funcionario { get; private set; }

/// <summary>Registra o funcionário que fez a venda (apenas registro).</summary>
public void DefinirFuncionario(Guid? funcionarioId) => FuncionarioId = funcionarioId;
```

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Domain.VendaTests`
Expected: PASS (incluindo os testes antigos de `VendaTests`).

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Domain/Entities/Venda.cs tests/RevendaApp.UnitTests/Domain/VendaTests.cs
git commit -m "feat: venda referencia o funcionario vendedor"
```

---

### Task 3: Persistência — configuração EF e migração

**Files:**
- Modify: `src/RevendaApp.Infrastructure/Configurations/VendaConfiguration.cs`
- Modify: `src/RevendaApp.Infrastructure/Configurations/FuncionarioConfiguration.cs`
- Create: migração em `src/RevendaApp.Infrastructure/Migrations/` (gerada pelo `dotnet-ef`)

**Interfaces:**
- Consumes: `Venda.FuncionarioId`, `Funcionario.HoraInicioTurno`, `Funcionario.HoraFimTurno` (Tasks 1–2).
- Produces: schema `Vendas.FuncionarioId` (uuid null, FK → `Funcionarios`), `Funcionarios.HoraInicioTurno`/`HoraFimTurno` (`time` null).

- [ ] **Step 1: Configurar o mapeamento**

`VendaConfiguration.cs` — após o bloco de `VendedorId`:

```csharp
// Funcionário que fez a venda (FK real; opcional para vendas históricas).
builder.Property(v => v.FuncionarioId).IsRequired(false);
builder.HasOne(v => v.Funcionario)
    .WithMany()
    .HasForeignKey(v => v.FuncionarioId)
    .OnDelete(DeleteBehavior.Restrict);
```

`FuncionarioConfiguration.cs` — junto aos demais campos:

```csharp
builder.Property(f => f.HoraInicioTurno);
builder.Property(f => f.HoraFimTurno);
```

- [ ] **Step 2: Gerar a migração**

Run:
```bash
timeout 300s dotnet-ef migrations add VendedorFuncionarioETurno --project src/RevendaApp.Infrastructure --startup-project src/RevendaApp.Infrastructure -o Migrations
```
Expected: cria `Migrations/<timestamp>_VendedorFuncionarioETurno.cs` com `AddColumn` em `Vendas.FuncionarioId` e em `Funcionarios.HoraInicioTurno`/`HoraFimTurno` + `CreateIndex`/`AddForeignKey`.

- [ ] **Step 3: Conferir a migração**

Abrir o arquivo gerado e confirmar: `FuncionarioId` é `nullable: true`; os turnos são `type: "time"`, `nullable: true`; a FK é `onDelete: ReferentialAction.Restrict`. **Não** deve haver `UPDATE` de backfill.

- [ ] **Step 4: Compilar e rodar a suíte unitária inteira**

Run: `timeout 300s dotnet build RevendaApp.slnx`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: build OK; suíte verde (a migração ainda não é aplicada em InMemory).

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Infrastructure/Configurations/VendaConfiguration.cs src/RevendaApp.Infrastructure/Configurations/FuncionarioConfiguration.cs src/RevendaApp.Infrastructure/Migrations/
git commit -m "feat: mapeamento e migracao de vendedor e turno"
```

---

### Task 4: Fluxo de venda — comando, validador e handler

**Files:**
- Modify: `src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommand.cs`
- Modify: `src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommandValidator.cs`
- Modify: `src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommandHandler.cs`
- Modify: `src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaCommand.cs`
- Modify: `src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaCommandHandler.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Vendas/RegistrarVendaCommandValidatorTests.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Vendas/RegistrarVendaCommandHandlerTests.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Admin/Vendas/EditarVendaCommandHandlerTests.cs`

**Interfaces:**
- Consumes: `Venda.DefinirFuncionario` (Task 2).
- Produces:
  - `RegistrarVendaCommand(..., decimal ValorEntrega = 0m, Guid? FuncionarioId = null)` — o novo parâmetro é **o último** e opcional.
  - `EditarVendaCommand(..., decimal ValorEntrega = 0m, Guid? FuncionarioId = null)`.

- [ ] **Step 1: Escrever os testes que falham**

Em `RegistrarVendaCommandValidatorTests` (o arquivo usa `InMemoryDbContextFactory.Create()` **sem** empresa e `CriarDbComProdutoAsync`; usar esse helper):

```csharp
[Fact]
public async Task Venda_exige_funcionario_quando_a_empresa_tem_funcionario_ativo()
{
    using var db = await CriarDbComProdutoAsync();
    db.Funcionarios.Add(new Funcionario("Ana", "Atendente"));
    await db.SaveChangesAsync();

    var produtoId = db.Produtos.First().Id;
    var validator = new RegistrarVendaCommandValidator(db);
    var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
        FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

    var resultado = await validator.ValidateAsync(command);

    Assert.False(resultado.IsValid);
    Assert.Contains(resultado.Errors, e => e.ErrorMessage.Contains("funcionário"));
}

[Fact]
public async Task Venda_aceita_sem_funcionario_quando_nao_ha_funcionario_ativo()
{
    using var db = await CriarDbComProdutoAsync();
    var produtoId = db.Produtos.First().Id;
    var validator = new RegistrarVendaCommandValidator(db);
    var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
        FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)]);

    var resultado = await validator.ValidateAsync(command);

    Assert.True(resultado.IsValid);
}

[Fact]
public async Task Venda_recusa_funcionario_inativo()
{
    using var db = await CriarDbComProdutoAsync();
    var f = new Funcionario("Ana", "Atendente");
    f.Desativar();
    db.Funcionarios.Add(f);
    await db.SaveChangesAsync();

    var produtoId = db.Produtos.First().Id;
    var validator = new RegistrarVendaCommandValidator(db);
    var command = new RegistrarVendaCommand(null, "Novo", "11999998888", "Rua 1",
        FormaPagamento.Dinheiro, 0m, [new ItemVendaInput(produtoId, 1)], FuncionarioId: f.Id);

    var resultado = await validator.ValidateAsync(command);

    Assert.False(resultado.IsValid);
}
```

Em `RegistrarVendaCommandHandlerTests` (reusar `CriarProdutoAsync`, `CriarClienteAsync` e `ComandoClienteExistente` já definidos no arquivo):

```csharp
[Fact]
public async Task Venda_grava_o_funcionario_informado()
{
    var (db, produto) = await CriarProdutoAsync();
    using var _ = db;
    var clienteId = await CriarClienteAsync(db);
    var funcionario = new Funcionario("Ana", "Atendente");
    db.Funcionarios.Add(funcionario);
    await db.SaveChangesAsync();
    var handler = new RegistrarVendaCommandHandler(db, TenantTeste.Contexto());

    var result = await handler.Handle(
        new RegistrarVendaCommand(clienteId, null, null, null, FormaPagamento.Dinheiro, 0m,
            [new ItemVendaInput(produto.Id, 1)], FuncionarioId: funcionario.Id),
        CancellationToken.None);

    var venda = await db.Vendas.SingleAsync(v => v.Id == result.VendaId);
    Assert.Equal(funcionario.Id, venda.FuncionarioId);
}
```

Em `EditarVendaCommandHandlerTests` (o arquivo já cria venda + handler; reusar o helper de cenário dele):

```csharp
[Fact]
public async Task Edicao_troca_o_funcionario_da_venda()
{
    // Reusar o setup do arquivo: criar venda com funcionário A via RegistrarAsync/handler,
    // criar funcionário B, enviar EditarVendaCommand(..., FuncionarioId: b.Id) e afirmar:
    // db.Vendas.Single(v => v.ExcluidaEm == null).FuncionarioId == b.Id
}
```

Implementar o teste com o setup existente do arquivo; o assert é o da linha acima.

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Vendas.RegistrarVendaCommandValidatorTests`
Expected: FAIL de compilação (`FuncionarioId` inexistente).

- [ ] **Step 3: Implementar**

`RegistrarVendaCommand.cs` — novo parâmetro no fim:

```csharp
public sealed record RegistrarVendaCommand(
    Guid? ClienteId,
    string? NomeClienteNovo,
    string? TelefoneClienteNovo,
    string? EnderecoClienteNovo,
    FormaPagamento FormaPagamento,
    decimal Desconto,
    IReadOnlyList<ItemVendaInput> Itens,
    decimal ValorEntrega = 0m,
    Guid? FuncionarioId = null) : ICommand<RegistrarVendaResult>;
```

`RegistrarVendaCommandValidator.cs` — adicionar ao final do construtor:

```csharp
// Funcionário é obrigatório quando a empresa tem ao menos um ativo; sem nenhum, a venda
// segue sem vendedor identificado (a empresa ainda não cadastrou funcionários).
RuleFor(x => x.FuncionarioId)
    .MustAsync(async (id, cancellationToken) =>
    {
        if (id is Guid funcionarioId)
        {
            return await db.Funcionarios.AnyAsync(f => f.Id == funcionarioId && f.Ativo, cancellationToken);
        }

        return !await db.Funcionarios.AnyAsync(f => f.Ativo, cancellationToken);
    })
    .WithMessage("Selecione o funcionário que fez a venda.");
```

`RegistrarVendaCommandHandler.cs` — após `venda.DefinirVendedor(vendedorId);`:

```csharp
venda.DefinirFuncionario(command.FuncionarioId);
```

`EditarVendaCommand.cs` — novo parâmetro no fim:

```csharp
public sealed record EditarVendaCommand(
    Guid VendaId,
    FormaPagamento FormaPagamento,
    decimal Desconto,
    IReadOnlyList<ItemVendaInput> Itens,
    decimal ValorEntrega = 0m,
    Guid? FuncionarioId = null) : ICommand<EditarVendaResult>;
```

`EditarVendaCommandHandler.cs` — passar `command.FuncionarioId` ao `RegistrarAsync`:

```csharp
new RegistrarVendaCommand(
    cliente.Id, null, null, null,
    command.FormaPagamento, command.Desconto, command.Itens,
    command.ValorEntrega, command.FuncionarioId),
```

`EditarVendaCommandValidator.cs` — a mesma regra do `RegistrarVendaCommandValidator` para `FuncionarioId` (obrigatório quando há funcionário ativo na empresa, e válido/ativo quando informado).

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Vendas.RegistrarVendaCommandValidatorTests`
Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Vendas.RegistrarVendaCommandHandlerTests`
Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Admin.Vendas.EditarVendaCommandHandlerTests`
Expected: PASS. Se algum teste antigo quebrar por não haver funcionário na empresa, o cenário antigo continua válido (sem funcionário ⇒ opcional) — não deve quebrar.

- [ ] **Step 5: Rodar a suíte unitária inteira**

Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5b: Provar (integração) que funcionário de outra empresa é recusado**

Adicionar em `tests/RevendaApp.IntegrationTests/TenancyIsolationTests.cs` (padrão do arquivo: `CreateDbContextCentral()` para preparar a empresa B, `CreateDbContext(empresaB)` para gravar o funcionário de B, handler com `FakeTenantContext` da empresa A):

```csharp
[Fact]
public async Task Venda_da_empresa_A_recusa_funcionario_da_empresa_B()
{
    // Cria funcionário na empresa B; valida RegistrarVendaCommand da empresa A com
    // FuncionarioId do funcionário de B -> validator inválido (id não encontrado no filtro do tenant).
}
```

Run: `timeout 900s dotnet test --project tests/RevendaApp.IntegrationTests -- --filter-class RevendaApp.IntegrationTests.Tests.TenancyIsolationTests`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommand.cs src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommandValidator.cs src/RevendaApp.Web/Features/Vendas/NovaVenda/RegistrarVendaCommandHandler.cs src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaCommand.cs src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaCommandHandler.cs src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaCommandValidator.cs tests/RevendaApp.UnitTests/Features/Vendas/ tests/RevendaApp.UnitTests/Features/Admin/Vendas/ tests/RevendaApp.IntegrationTests/TenancyIsolationTests.cs
git commit -m "feat: venda e edicao gravam o funcionario vendedor"
```

---

### Task 5: Cadastro de funcionário — comando, validador, auditoria e UI

**Files:**
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/CriarFuncionarioCommand.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/EditarFuncionarioCommand.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/CriarFuncionarioCommandHandler.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/EditarFuncionarioCommandHandler.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionarioCommandValidator.cs`
- Modify: `src/RevendaApp.Web/Common/Despesas/DescritorCadastro.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionarioDialog.razor`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/FuncionariosTab.razor`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/FuncionariosHandlerTests.cs`

**Interfaces:**
- Consumes: `Funcionario.DefinirTurno` (Task 1).
- Produces:
  - `CriarFuncionarioCommand(..., Guid? UsuarioId = null, TimeOnly? HoraInicioTurno = null, TimeOnly? HoraFimTurno = null)`
  - `EditarFuncionarioCommand(..., Guid? UsuarioId = null, TimeOnly? HoraInicioTurno = null, TimeOnly? HoraFimTurno = null)`

- [ ] **Step 1: Escrever os testes que falham**

Em `FuncionariosHandlerTests`:

```csharp
[Fact]
public async Task Cadastro_de_funcionario_grava_o_turno()
{
    var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
    var handler = new CriarFuncionarioCommandHandler(db, TenantTeste.Contexto());

    var id = await handler.Handle(
        new CriarFuncionarioCommand("Ana", "Atendente",
            HoraInicioTurno: new TimeOnly(8, 0), HoraFimTurno: new TimeOnly(18, 0)),
        CancellationToken.None);

    var funcionario = await db.Funcionarios.SingleAsync(f => f.Id == id);
    Assert.Equal(new TimeOnly(8, 0), funcionario.HoraInicioTurno);
    Assert.Equal(new TimeOnly(18, 0), funcionario.HoraFimTurno);
}

[Fact]
public async Task Edicao_que_muda_so_o_turno_grava_auditoria()
{
    // Cria funcionário sem turno; edita só o turno; assert que existe RegistroAuditoria
    // com Acao == FuncionarioEditado e Detalhes contendo "turno".
}
```

O segundo teste segue o padrão de `Edicao_que_muda_so_descricao_e_foto_do_funcionario_grava_auditoria` já existente no arquivo.

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Despesas.FuncionariosHandlerTests`
Expected: FAIL de compilação.

- [ ] **Step 3: Implementar**

Comandos: acrescentar os dois `TimeOnly?` opcionais no fim.

Handlers: no `Criar`, passar o turno ao construtor e chamar `DefinirTurno`; no `Editar`, chamar `funcionario.DefinirTurno(command.HoraInicioTurno, command.HoraFimTurno)` **antes** do retrato `depois` (para a auditoria capturar a mudança). Ajustar o construtor de `Funcionario` para aceitar o turno **ou** chamar `DefinirTurno` logo após criar (preferir o método, sem mexer na assinatura do construtor).

Validadores (`Criar` e `Editar`): regra de par + início ≠ fim:

```csharp
RuleFor(x => x).Must(x => x.HoraInicioTurno is null == x.HoraFimTurno is null)
    .WithMessage("Informe o início e o fim do turno, ou nenhum dos dois.");
RuleFor(x => x).Must(x => x.HoraInicioTurno != x.HoraFimTurno)
    .WithMessage("O início e o fim do turno não podem ser iguais.");
```

`DescritorCadastro.Funcionario`: acrescentar o turno ao retrato:

```csharp
+ (funcionario.HoraInicioTurno is { } inicio && funcionario.HoraFimTurno is { } fim
    ? $" | turno {inicio:HH\\:mm}-{fim:HH\\:mm}"
    : " | sem turno")
```

`FuncionarioDialog.razor`: adicionar dois `MudTimePicker` (`_horaInicio`/`_horaFim`, `TimeOnly?`), preencher no `OnInitializedAsync` a partir do item, e enviar nos comandos. `FuncionariosTab.razor`: nova coluna `Turno` exibindo `@(context.HoraInicioTurno is { } i && context.HoraFimTurno is { } f ? $"{i:HH\\:mm}-{f:HH\\:mm}" : "—")`.

> `FuncionarioListItem` ganha `TimeOnly? HoraInicioTurno = null, TimeOnly? HoraFimTurno = null` no fim do record, e o `ListarFuncionariosQueryHandler` projeta os campos. Como são opcionais, os 4 callers atuais compilam sem mudança.

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Despesas.FuncionariosHandlerTests`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Funcionarios/ src/RevendaApp.Web/Common/Despesas/DescritorCadastro.cs tests/RevendaApp.UnitTests/Features/Despesas/FuncionariosHandlerTests.cs
git commit -m "feat: cadastro de funcionario com turno e auditoria"
```

---

### Task 6: Listagem de funcionários para o seletor (turno atual + usuário logado)

**Files:**
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQuery.cs`
- Modify: `src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQueryHandler.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Despesas/ListarFuncionariosParaVendaTests.cs`

**Interfaces:**
- Consumes: `TurnoFuncionario.EstaAtivoAgora`, `UsuarioAtual.ObterAsync`.
- Produces:
  - `ListarFuncionariosQuery(bool IncluirInativos = false, bool ParaVenda = false)` — com `ParaVenda = true`, ordena por turno atual e preenche `EhUsuarioAtual`; sem ele, comportamento atual inalterado.
  - `FuncionarioListItem` ganha `bool EhUsuarioAtual = false` no fim (além dos turnos da Task 5).

- [ ] **Step 1: Escrever os testes que falham**

`tests/RevendaApp.UnitTests/Features/Despesas/ListarFuncionariosParaVendaTests.cs`:

```csharp
using System.Security.Claims;

using RevendaApp.Domain.Entities;
using RevendaApp.Infrastructure.Identity;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Features.Despesas.Funcionarios;

namespace RevendaApp.UnitTests.Features.Despesas;

public class ListarFuncionariosParaVendaTests
{
    [Fact]
    public async Task ParaVenda_coloca_quem_esta_no_turno_primeiro()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var foraDoTurno = new Funcionario("Zuleica", "Atendente");
        foraDoTurno.DefinirTurno(new TimeOnly(20, 0), new TimeOnly(23, 0));
        var noTurno = new Funcionario("Ana", "Atendente");
        noTurno.DefinirTurno(new TimeOnly(0, 0), new TimeOnly(23, 59));
        db.Funcionarios.AddRange(foraDoTurno, noTurno);
        await db.SaveChangesAsync();

        // 2026-12-10 18:00 UTC = 15:00 BRT.
        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto(),
            timeProvider: new FakeTimeProvider(new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc)));
        var lista = await handler.Handle(new ListarFuncionariosQuery(ParaVenda: true), CancellationToken.None);

        Assert.Equal("Ana", lista[0].Nome); // no turno, apesar do nome alfabeticamente posterior
    }

    [Fact]
    public async Task ParaVenda_marca_o_funcionario_do_usuario_logado()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        var usuario = new ApplicationUser { Id = Guid.NewGuid(), UserName = "ana@x.com", Email = "ana@x.com", Nome = "Ana" };
        db.Users.Add(usuario);
        var f = new Funcionario("Ana", "Atendente", usuarioId: usuario.Id);
        db.Funcionarios.Add(f);
        await db.SaveChangesAsync();

        var auth = new FakeAuthenticationStateProvider(
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Email!));
        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto(), authStateProvider: auth);
        var lista = await handler.Handle(new ListarFuncionariosQuery(ParaVenda: true), CancellationToken.None);

        Assert.True(lista.Single(x => x.Id == f.Id).EhUsuarioAtual);
    }

    [Fact]
    public async Task Sem_ParaVenda_mantem_ordem_alfabetica()
    {
        using var db = InMemoryDbContextFactory.Create(TenantTeste.EmpresaId);
        db.Funcionarios.AddRange(new Funcionario("Zuleica", "Atendente"), new Funcionario("Ana", "Atendente"));
        await db.SaveChangesAsync();

        var handler = new ListarFuncionariosQueryHandler(db, TenantTeste.Contexto());
        var lista = await handler.Handle(new ListarFuncionariosQuery(), CancellationToken.None);

        Assert.Equal(new[] { "Ana", "Zuleica" }, lista.Select(x => x.Nome));
    }
}
```

> `FakeTimeProvider` (`TestHelpers/FakeTimeProvider.cs`) recebe `DateTime` UTC; `FakeAuthenticationStateProvider` aceita `params Claim[]`. Ambos já existem.

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Despesas.ListarFuncionariosParaVendaTests`
Expected: FAIL de compilação (`ParaVenda`, `EhUsuarioAtual`).

- [ ] **Step 3: Implementar**

`ListarFuncionariosQuery`:

```csharp
public sealed record ListarFuncionariosQuery(bool IncluirInativos = false, bool ParaVenda = false)
    : IQuery<IReadOnlyList<FuncionarioListItem>>;

public sealed record FuncionarioListItem(
    Guid Id, string Nome, string Cargo, string? Foto, Guid? UsuarioId,
    string? UsuarioEmail, bool Ativo, string? Descricao = null,
    TimeOnly? HoraInicioTurno = null, TimeOnly? HoraFimTurno = null,
    bool EhUsuarioAtual = false);
```

`ListarFuncionariosQueryHandler`: adicionar parâmetros opcionais `TimeProvider? timeProvider = null` e `AuthenticationStateProvider? authStateProvider = null`. Quando `ParaVenda`:

1. Determinar `usuarioId` via `UsuarioAtual.ObterAsync(authStateProvider, db, ct)` (só se `authStateProvider` não nulo).
2. `agora = TimeOnly.FromDateTime(BrasilTimeZone.ParaBrasilia((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime))`.
3. Ordenar: `OrderByDescending(f => TurnoFuncionario.EstaAtivoAgora(...)).ThenBy(f => f.Nome)`.
4. `EhUsuarioAtual = f.UsuarioId is { } uid && uid == usuarioId`.

Sem `ParaVenda`: manter `OrderBy(f => f.Nome)` e `EhUsuarioAtual = false`.

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Despesas.ListarFuncionariosParaVendaTests`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQuery.cs src/RevendaApp.Web/Features/Despesas/Funcionarios/ListarFuncionariosQueryHandler.cs tests/RevendaApp.UnitTests/Features/Despesas/ListarFuncionariosParaVendaTests.cs
git commit -m "feat: listagem de funcionarios prioriza quem esta no turno"
```

---

### Task 7: Seletor na modal de Nova Venda e na edição de venda

**Files:**
- Modify: `src/RevendaApp.Web/Features/Vendas/NovaVenda/NovaVendaDialog.razor`
- Modify: `src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaDialog.razor`
- Modify: `src/RevendaApp.Web/Features/Admin/Vendas/ObterVendaParaEdicaoQuery.cs`
- Modify: `src/RevendaApp.Web/Features/Admin/Vendas/ObterVendaParaEdicaoQueryHandler.cs`
- Test: `tests/RevendaApp.UnitTests/Components/NovaVendaDialogTests.cs` (se existir) ou adicionar teste de handler `ObterVendaParaEdicaoQuery`

**Interfaces:**
- Consumes: `ListarFuncionariosQuery(ParaVenda: true)`, `RegistrarVendaCommand.FuncionarioId`, `EditarVendaCommand.FuncionarioId`.
- Produces: `ObterVendaParaEdicaoResult` ganha `Guid? FuncionarioId` (último campo).

- [ ] **Step 1: Escrever o teste que falha**

Em `ObterVendaParaEdicaoQueryHandlerTests` (ou o arquivo equivalente já existente):

```csharp
[Fact]
public async Task Obter_venda_para_edicao_devolve_o_funcionario()
{
    // Cria venda com FuncionarioId preenchido; handler devolve o mesmo id em
    // ObterVendaParaEdicaoResult.FuncionarioId.
}
```

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Admin.Vendas.ObterVendaParaEdicaoQueryHandlerTests`
Expected: FAIL de compilação.

- [ ] **Step 3: Implementar**

`ObterVendaParaEdicaoResult`: acrescentar `Guid? FuncionarioId = null` no fim; handler projeta `venda.FuncionarioId`.

`NovaVendaDialog.razor`:
- Campo `private IReadOnlyList<FuncionarioListItem> _funcionarios = [];` e `private Guid? _funcionarioId;`
- Em `OnInitializedAsync`: `_funcionarios = await Sender.Send(new ListarFuncionariosQuery(ParaVenda: true));` e pré-selecionar `_funcionarioId = _funcionarios.FirstOrDefault(f => f.EhUsuarioAtual)?.Id ?? (temAtivos ? _funcionarios[0].Id : null);`
- Marcação, antes do `MudSelect` de forma de pagamento:

```razor
<MudSelect T="Guid?" @bind-Value="_funcionarioId" Label="Funcionário que fez a venda"
           Variant="Variant.Outlined" Class="mb-4" Disabled="_podeConfigurarVenda == false"
           HelperText="@(_funcionarios.Count == 0 ? "Cadastre funcionários em Configurações → Funcionários para identificar o vendedor." : null)">
    @foreach (var f in _funcionarios)
    {
        <MudSelectItem T="Guid?" Value="@((Guid?)f.Id)">@f.Nome</MudSelectItem>
    }
</MudSelect>
```

- Em `ConfirmarAsync`, passar `FuncionarioId: _funcionarioId` no `RegistrarVendaCommand`.
- O `Confirmar` continua habilitado quando `_funcionarios.Count == 0` (campo opcional nesse caso); a obrigatoriedade real é do validador no servidor.

`EditarVendaDialog.razor`: mesmo seletor, carregado com `ListarFuncionariosQuery(ParaVenda: true)`, pré-selecionado com o `FuncionarioId` da venda e enviado em `EditarVendaCommand`.

**Efeito colateral obrigatório:** `tests/RevendaApp.UnitTests/Components/NovaVendaDialogTests.cs` tem um `SenderQueRecusaVenda` que lança `NotSupportedException` para consultas não esperadas. Como a modal passa a enviar `ListarFuncionariosQuery`, adicionar ao `switch` de `Send<TResponse>(IQuery<TResponse> query)`:

```csharp
case ListarFuncionariosQuery:
    return ValueTask.FromResult((TResponse)(object)new List<FuncionarioListItem>
    {
        new(Guid.NewGuid(), "Ana", "Atendente", null, null, null, true, EhUsuarioAtual: true),
    });
```

(sem isso, os dois testes de componente de `NovaVendaDialogTests` quebram com `NotSupportedException`).

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Admin.Vendas.ObterVendaParaEdicaoQueryHandlerTests`
Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Components.NovaVendaDialogTests`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Vendas/NovaVenda/NovaVendaDialog.razor src/RevendaApp.Web/Features/Admin/Vendas/EditarVendaDialog.razor src/RevendaApp.Web/Features/Admin/Vendas/ObterVendaParaEdicaoQuery.cs src/RevendaApp.Web/Features/Admin/Vendas/ObterVendaParaEdicaoQueryHandler.cs tests/RevendaApp.UnitTests/
git commit -m "feat: seletor de funcionario na nova venda e edicao"
```

---

### Task 8: Relatório de vendas por funcionário — query, handler e testes

**Files:**
- Modify: `src/RevendaApp.Web/Features/Relatorios/Vendas/ObterRelatorioVendasQuery.cs`
- Modify: `src/RevendaApp.Web/Features/Relatorios/Vendas/ObterRelatorioVendasQueryHandler.cs`
- Test: `tests/RevendaApp.UnitTests/Features/Relatorios/ObterRelatorioVendasQueryHandlerTests.cs`
- Test: `tests/RevendaApp.IntegrationTests/RelatoriosIsolationTests.cs`

**Interfaces:**
- Consumes: `Venda.FuncionarioId`, `VendaLucro.Reconhecido`.
- Produces:
  - `ObterRelatorioVendasQuery(PeriodoMes Periodo, Guid? FuncionarioId = null)`
  - `RelatorioVendasResult(..., IReadOnlyList<VendaPorFuncionario> PorFuncionario)` — campo **novo no fim**.
  - `VendaPorFuncionario(Guid? FuncionarioId, string Nome, int Quantidade, decimal Faturamento, decimal Lucro, decimal Desconto, decimal TicketMedio)`

- [ ] **Step 1: Escrever os testes que falham**

Em `ObterRelatorioVendasQueryHandlerTests`:

```csharp
[Fact]
public async Task Vendas_agrupa_por_funcionario_e_soma_o_nao_informado()
{
    var (db, cliente, produto) = await CriarBaseAsync();
    var ana = new Funcionario("Ana", "Atendente");
    db.Funcionarios.Add(ana);
    var comFuncionario = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
        new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
    comFuncionario.DefinirFuncionario(ana.Id);
    db.Vendas.Add(comFuncionario);
    db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 50m,
        new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
    await db.SaveChangesAsync();
    var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

    var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026), CancellationToken.None);

    Assert.Equal(100m, resultado.PorFuncionario.Single(x => x.FuncionarioId == ana.Id).Faturamento);
    Assert.Equal(50m, resultado.PorFuncionario.Single(x => x.FuncionarioId is null).Faturamento);
    Assert.Equal("Não informado", resultado.PorFuncionario.Single(x => x.FuncionarioId is null).Nome);
    Assert.Equal(resultado.FaturamentoTotal, resultado.PorFuncionario.Sum(x => x.Faturamento));
}

[Fact]
public async Task Filtro_por_funcionario_afeta_todos_os_agregados()
{
    var (db, cliente, produto) = await CriarBaseAsync();
    var ana = new Funcionario("Ana", "Atendente");
    db.Funcionarios.Add(ana);
    var v1 = NovaVenda(cliente, produto, FormaPagamento.Pix, 100m,
        new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
    v1.DefinirFuncionario(ana.Id);
    db.Vendas.Add(v1);
    db.Vendas.Add(NovaVenda(cliente, produto, FormaPagamento.Pix, 50m,
        new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc)));
    await db.SaveChangesAsync();
    var handler = new ObterRelatorioVendasQueryHandler(db, TenantTeste.Contexto());

    var resultado = await handler.Handle(new ObterRelatorioVendasQuery(Novembro2026, ana.Id), CancellationToken.None);

    Assert.Equal(100m, resultado.FaturamentoTotal);
    Assert.Equal(1, resultado.QuantidadeVendas);
    Assert.Single(resultado.PorFuncionario);
}
```

Em `RelatoriosIsolationTests`, adicionar um teste no padrão dos existentes:

```csharp
[Fact]
public async Task Relatorio_por_funcionario_nao_mostra_venda_de_outra_empresa()
{
    // Empresa A: funcionário + venda 100; Empresa B: funcionário + venda 200.
    // Handler da A devolve só a venda da A no PorFuncionario (controle positivo + ausência de B).
}
```

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Relatorios.ObterRelatorioVendasQueryHandlerTests`
Expected: FAIL de compilação.

- [ ] **Step 3: Implementar**

`ObterRelatorioVendasQuery.cs`:

```csharp
public sealed record ObterRelatorioVendasQuery(PeriodoMes Periodo, Guid? FuncionarioId = null)
    : IQuery<RelatorioVendasResult>;

public sealed record RelatorioVendasResult(
    PeriodoMes Periodo,
    IReadOnlyList<VendaDoDia> PorDia,
    IReadOnlyList<VendaPorFormaNoMes> PorForma,
    decimal FaturamentoTotal,
    decimal LucroTotal,
    decimal DescontoTotal,
    int QuantidadeVendas,
    decimal TicketMedio,
    IReadOnlyList<VendaPorFuncionario> PorFuncionario);

public sealed record VendaPorFuncionario(
    Guid? FuncionarioId, string Nome, int Quantidade,
    decimal Faturamento, decimal Lucro, decimal Desconto, decimal TicketMedio);
```

`ObterRelatorioVendasQueryHandler.Handle`:
1. Adicionar `.Where(... && (query.FuncionarioId == null || v.FuncionarioId == query.FuncionarioId))` à consulta.
2. Depois de `porForma`, montar `porFuncionario`:

```csharp
// Nomes: consulta tenant-bound incluindo inativos (histórico). Venda sem funcionário -> "Não informado".
var funcionarioIds = vendas.Where(v => v.FuncionarioId is not null)
    .Select(v => v.FuncionarioId!.Value).Distinct().ToList();
var nomes = funcionarioIds.Count == 0
    ? new Dictionary<Guid, string>()
    : await db.Funcionarios.AsNoTracking()
        .Where(f => funcionarioIds.Contains(f.Id))
        .ToDictionaryAsync(f => f.Id, f => f.Nome, cancellationToken);

var porFuncionario = vendas
    .GroupBy(v => v.FuncionarioId)
    .Select(g => new VendaPorFuncionario(
        g.Key,
        g.Key is { } id ? nomes.GetValueOrDefault(id, "Funcionário removido") : "Não informado",
        g.Count(),
        g.Sum(v => v.ValorTotal),
        VendaLucro.Reconhecido(g),
        g.Sum(v => v.Desconto),
        g.Count() == 0 ? 0m : g.Sum(v => v.ValorTotal) / g.Count()))
    .OrderByDescending(x => x.Faturamento)
    .ToList();
```

3. Passar `porFuncionario` no construtor de `RelatorioVendasResult`.

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Features.Relatorios.ObterRelatorioVendasQueryHandlerTests`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5: Rodar o teste de isolamento (Postgres real)**

Run: `timeout 900s dotnet test --project tests/RevendaApp.IntegrationTests -- --filter-class RevendaApp.IntegrationTests.Tests.RelatoriosIsolationTests`
Expected: PASS (inclui o novo teste).

- [ ] **Step 6: Commit**

```bash
git add src/RevendaApp.Web/Features/Relatorios/Vendas/ObterRelatorioVendasQuery.cs src/RevendaApp.Web/Features/Relatorios/Vendas/ObterRelatorioVendasQueryHandler.cs tests/RevendaApp.UnitTests/Features/Relatorios/ObterRelatorioVendasQueryHandlerTests.cs tests/RevendaApp.IntegrationTests/RelatoriosIsolationTests.cs
git commit -m "feat: relatorio de vendas agrupa e filtra por funcionario"
```

---

### Task 9: UI do relatório — filtro e tabela por funcionário

**Files:**
- Modify: `src/RevendaApp.Web/Features/Relatorios/Vendas/RelatorioVendas.razor`
- Test: `tests/RevendaApp.UnitTests/Components/RelatorioVendasTests.cs` (novo)

**Interfaces:**
- Consumes: `ObterRelatorioVendasQuery(Periodo, FuncionarioId)`, `RelatorioVendasResult.PorFuncionario`, `ListarFuncionariosQuery`.
- Produces: nada para tarefas seguintes.

- [ ] **Step 1: Escrever o teste de componente que falha**

Criar `tests/RevendaApp.UnitTests/Components/RelatorioVendasTests.cs` no padrão de `RelatorioEstoqueTests.cs` (bUnit já referenciado). O `ISender` de teste responde `ObterRelatorioVendasQuery` com um resultado contendo `PorFuncionario` com um item "Não informado", e `ListarFuncionariosQuery` com lista vazia:

```csharp
[Fact]
public async Task Relatorio_exibe_tabela_por_funcionario_com_bucket_nao_informado()
{
    await using var ctx = new BunitContext();
    ctx.JSInterop.Mode = JSRuntimeMode.Loose;
    ctx.Services.AddMudServices();
    ctx.Services.AddSingleton<ISender>(new SenderRelatorioComPorFuncionario());

    var cut = ctx.Render<RelatorioVendas>();
    cut.WaitForAssertion(() => Assert.Contains("Não informado", cut.Markup, StringComparison.Ordinal));
    Assert.Contains("Por funcionário", cut.Markup, StringComparison.Ordinal);
}
```

O `SenderRelatorioComPorFuncionario` implementa `ISender` como em `NovaVendaDialogTests.SenderQueRecusaVenda` (sobrecargas `IQuery`/`ICommand`), devolvendo `RelatorioVendasResult` com `PorFuncionario = [new(null, "Não informado", 1, 50m, 10m, 0m, 50m)]` e demais coleções vazias.

- [ ] **Step 2: Rodar e confirmar que falha**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Components.RelatorioVendasTests`
Expected: FAIL (teste/arquivo inexistente).

- [ ] **Step 3: Implementar**

`RelatorioVendas.razor`:
- Campo `private IReadOnlyList<FuncionarioListItem> _funcionarios = [];` e `private Guid? _funcionarioFiltro;`
- Em `OnInitializedAsync`: carregar funcionários (`ListarFuncionariosQuery(IncluirInativos: true)`) e depois `CarregarAsync()`.
- No topo do conteúdo (dentro do `RelatorioShell`), um `MudSelect T="Guid?"` "Funcionário" com opção "Todos" (valor `null`) + os funcionários; `ValueChanged` chama `CarregarAsync()`.
- `CarregarAsync` envia `new ObterRelatorioVendasQuery(_periodo, _funcionarioFiltro)`.
- Nova `MudPaper` com título "Por funcionário" e `MudTable Items="_resultado.PorFuncionario"`, colunas Nome, Quantidade, Faturamento, Lucro, Desconto, Ticket médio; `FooterContent` com os totais (`FaturamentoTotal`/`LucroTotal`).

- [ ] **Step 4: Rodar e confirmar verde**

Run: `timeout 300s dotnet test --project tests/RevendaApp.UnitTests -- --filter-class RevendaApp.UnitTests.Components.RelatorioVendasTests`
Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/RevendaApp.Web/Features/Relatorios/Vendas/RelatorioVendas.razor tests/RevendaApp.UnitTests/Components/RelatorioVendasTests.cs
git commit -m "feat: filtro e tabela por funcionario no relatorio de vendas"
```

---

### Task 10: Validação final — build, formatação e suítes

**Files:**
- Nenhum arquivo novo; apenas verificação e eventuais correções pontuais.

- [ ] **Step 1: Build**

Run: `timeout 300s dotnet build RevendaApp.slnx`
Expected: 0 erros.

- [ ] **Step 2: Formatação (passo do CI)**

Run: `timeout 300s dotnet format RevendaApp.slnx --no-restore --verify-no-changes`
Expected: sem alterações. Se apontar arquivos, rodar `dotnet format RevendaApp.slnx --no-restore` e commitar o ajuste.

- [ ] **Step 3: Suíte unitária completa**

Run: `timeout 600s dotnet test --project tests/RevendaApp.UnitTests`
Expected: PASS.

- [ ] **Step 4: Suíte de integração completa**

Run: `timeout 1800s dotnet test --project tests/RevendaApp.IntegrationTests`
Expected: PASS. Se travar na inicialização da fixture, remover o volume (`docker volume ls | grep revendaapp` e `docker volume rm <nome>`) e repetir — ver gotcha no CLAUDE.md.

- [ ] **Step 5: Commit final (se houve ajuste de formatação)**

```bash
git add -u
git commit -m "chore: formatacao final da feature de vendedor"
```
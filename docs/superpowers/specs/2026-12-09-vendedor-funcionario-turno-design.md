# Vendedor por funcionário, turno e relatório por funcionário — design

Data: 2026-12-09
Status: aprovado em brainstorming (domínio, fluxo de venda, relatório)

## 1. Objetivo

Registrar **quem fisicamente vendeu** cada venda, separando esse dado de **quem digitou no
sistema**. Hoje `Venda.VendedorId` guarda o usuário do login (preenchido automaticamente por
`UsuarioAtual` a partir do cookie); isso não cobre funcionário sem login (atendente, entregador)
nem permite totalizar vendas por pessoa de forma explícita.

A entrega tem três partes:

1. **Seletor de funcionário** na modal de Nova Venda (e na edição de venda), gravando
   `Venda.FuncionarioId`.
2. **Relatório de vendas por funcionário** (filtro e totalização) dentro do relatório de vendas
   existente.
3. **Turno do funcionário** (horário de início/fim) usado para **priorizar na ordenação** do
   seletor o funcionário do turno atual — todos continuam aparecendo.

O módulo é **multi-empresa**: `Venda` e `Funcionario` já são filtradas por `EmpresaId`
(filtro global + interceptor). Nenhuma entidade nova entra na lista de filtros.

## 2. Fora de escopo

- Substituir/aposentar `VendedorId`. Ele **permanece** como trilha de auditoria (quem registrou).
- Escalas por dia da semana, múltiplos turnos por dia, feriados, ponto/controle de jornada.
  O turno é **um** intervalo por funcionário (`HoraInicioTurno`/`HoraFimTurno`).
- Backfill do histórico: vendas antigas ficam com `FuncionarioId = null` e aparecem como
  **"Não informado"** no relatório.
- Mudança no cálculo de lucro: o relatório reaproveita `VendaLucro.Reconhecido`.
- Permissão nova: seguir as regras atuais (seletor disponível a quem já cria venda; cadastro de
  funcionário continua restrito a `Admin`).

## 3. Domínio

### 3.1 `Funcionario` (existente, ganha turno)

| Campo | Regra |
|---|---|
| `TimeOnly? HoraInicioTurno` | opcional |
| `TimeOnly? HoraFimTurno` | opcional |
| `DefinirTurno(TimeOnly? inicio, TimeOnly? fim)` | aceita **ambos** ou **nenhum**; lança `ArgumentException` se só um vier ou se `inicio == fim`. Turno pode cruzar a meia-noite (ex.: 18:00→02:00). |

O turno é opcional: funcionário sem turno simplesmente não entra na priorização do seletor
(aparece na ordem alfabética normal).

### 3.2 `Venda` (existente, ganha funcionário)

| Campo | Regra |
|---|---|
| `Guid? FuncionarioId` | opcional no domínio (a obrigatoriedade de UI é regra do fluxo, ver §5) |
| `Funcionario? Funcionario` | navegação opcional |
| `DefinirFuncionario(Guid? funcionarioId)` | setter; `null` limpa |
| `VendedorId` (existente) | **mantido** — usuário que registrou no sistema |

### 3.3 Helper `Common/Funcionarios/TurnoFuncionario.cs`

```csharp
internal static class TurnoFuncionario
{
    // Turno normal (inicio < fim): inicio <= agora < fim.
    // Turno que cruza a meia-noite (inicio > fim): agora >= inicio || agora < fim.
    // Sem turno (qualquer lado nulo): false.
    public static bool EstaAtivoAgora(TimeOnly? inicio, TimeOnly? fim, TimeOnly agora);
}
```

`internal` e provado por teste unitário via `<InternalsVisibleTo>` (mesmo padrão dos demais
helpers internos do projeto).

## 4. Persistência

- `VendaConfiguration`: `builder.Property(v => v.FuncionarioId).IsRequired(false)` +
  `HasOne(v => v.Funcionario).WithMany().HasForeignKey(v => v.FuncionarioId).OnDelete(Restrict)`.
  (FK real para `Funcionarios`; ao contrário de `VendedorId`, que é guid solto sem FK.)
- `FuncionarioConfiguration`: colunas `time` para os dois turnos (nullable).
- Migração nova `VendedorFuncionarioETurno`: `AddColumn` em `Vendas.FuncionarioId` (uuid nullable)
  e em `Funcionarios.HoraInicioTurno`/`HoraFimTurno` (time nullable) + FK/índice.
  **Sem backfill** — dados existentes ficam nulos.
- `FiltrosGlobaisTests`: **sem alteração** (as duas entidades já estão na lista travada).

## 5. Fluxo de venda

### 5.1 `RegistrarVendaCommand`

- Ganha `Guid? FuncionarioId = null` (parâmetro opcional no fim, para não quebrar chamadas
  existentes em teste).
- `RegistrarVendaCommandHandler.RegistrarAsync` chama `venda.DefinirFuncionario(command.FuncionarioId)`
  junto de `DefinirVendedor`.

### 5.2 Validação (`RegistrarVendaCommandValidator`)

- `FuncionarioId`, quando informado, precisa existir, estar **ativo** e ser da empresa. Como
  `db.Funcionarios` é filtrado por tenant, um id de outra empresa falha como "não encontrado".
- **Regra de obrigatoriedade (decidida):** o campo é **obrigatório quando a empresa tiver ao menos
  um funcionário ativo**; se não houver nenhum funcionário ativo, é **opcional** (venda segue com
  `FuncionarioId = null` → "Não informado"). Mensagem: "Selecione o funcionário que fez a venda."

### 5.3 Edição de venda

- `EditarVendaCommand` ganha `Guid? FuncionarioId = null`; o handler repassa ao `RegistrarAsync`
  na recriação (permite corrigir o vendedor). `EditarVendaDialog` ganha o mesmo seletor.

## 6. Seletor na modal de Nova Venda (`NovaVendaDialog.razor`)

- Carrega `ListarFuncionariosQuery()` (só ativos) no `OnInitializedAsync`.
- **Ordenação:** primeiro quem está **no turno agora** (segundo `TurnoFuncionario` com o "agora"
  de Brasília via `TimeProvider`), depois os demais; dentro de cada grupo, por nome. Todos
  aparecem.
- **Pré-seleção:** funcionário vinculado ao usuário logado (`Funcionario.UsuarioId == usuário`),
  se houver e estiver ativo.
- `MudSelect` de funcionário acima/ao lado da forma de pagamento. Quando a empresa **não tem**
  funcionário ativo, o campo fica opcional e exibe aviso "Cadastre funcionários em Configurações →
  Funcionários para identificar o vendedor." Quando tem, o `Confirmar` exige seleção.
- `FuncionarioListItem` ganha `HoraInicioTurno`, `HoraFimTurno`, `EhUsuarioAtual`. Para não
  quebrar os callers atuais (`RelatorioDespesas`, `DespesaDialog`, `FuncionariosTab`,
  `TenancyIsolationTests`), os novos campos entram como parâmetros opcionais no record e a
  resolução de `EhUsuarioAtual`/ordenação fica num caminho novo (query/handler dedicado ou
  `ListarFuncionariosQuery` com `ParaVenda = true`), sem alterar o comportamento default.

## 7. Cadastro de funcionário

- `FuncionarioDialog`: dois `MudTimePicker` (início/fim), ambos ou nenhum; validação de par no
  cliente e no servidor.
- `CriarFuncionarioCommand` / `EditarFuncionarioCommand` ganham `TimeOnly? HoraInicioTurno`,
  `TimeOnly? HoraFimTurno`; validadores checam "ambos ou nenhum" e `inicio != fim`.
- `DescritorCadastro.Funcionario` inclui o turno (para a auditoria de edição registrar mudança de
  horário); `FuncionariosTab` exibe a coluna Turno.

## 8. Relatório de vendas por funcionário (`/relatorios/vendas`)

- `ObterRelatorioVendasQuery(PeriodoMes Periodo, Guid? FuncionarioId = null)`: o filtro aplica a
  **todos** os agregados (por dia, por forma, totais, ticket médio).
- Novo agregado no `RelatorioVendasResult`:
  `IReadOnlyList<VendaPorFuncionario> PorFuncionario`, onde
  `VendaPorFuncionario(Guid? FuncionarioId, string Nome, int Quantidade, decimal Faturamento,
  decimal Lucro, decimal Desconto, decimal TicketMedio)`.
  - Nomes resolvidos por consulta **tenant-bound** que inclui funcionários **inativos** (histórico);
    `FuncionarioId` nulo → bucket **"Não informado"**.
  - `Lucro` via `VendaLucro.Reconhecido` (mesma regra do dashboard/relatório).
  - Ordenado por faturamento decrescente.
- UI: `MudSelect` de funcionário (Todos + ativos) na página do relatório e tabela
  "Por funcionário". O filtro e a tabela convivem com o `RelatorioShell` (mês/ano já existentes).

## 9. Testes (TDD)

**Domínio**
- `TurnoFuncionario`: turno normal dentro/fora, virada de meia-noite, bordas (`agora == inicio`,
  `agora == fim`), sem turno → false.
- `Funcionario.DefinirTurno`: ambos, nenhum, só um → lança, `inicio == fim` → lança.
- `Venda.DefinirFuncionario`: set e limpa.

**Validadores**
- `RegistrarVendaCommandValidator`: obrigatório com funcionário ativo na empresa; opcional sem
  nenhum ativo; recusa id inexistente/inativo/de outra empresa.
- `Criar/EditarFuncionarioCommandValidator`: turno "ambos ou nenhum", `inicio != fim`.

**Handlers**
- `RegistrarVendaCommandHandler`: grava `FuncionarioId`; mantém `VendedorId`.
- `EditarVendaCommandHandler`: troca de funcionário reflete na venda recriada.
- `ListarFuncionariosQuery`: `EhUsuarioAtual` e ordenação por turno atual (com `TimeProvider`
  controlado).

**Relatório**
- Agrupa por funcionário; filtro por funcionário; bucket "Não informado"; ticket médio por
  funcionário; lucro de fiado na proporção paga (reuso de `VendaLucro`).

**Integração / isolamento**
- Venda com `FuncionarioId` de outra empresa é recusada.
- Relatório por funcionário não vaza dados de outra empresa (`RelatoriosIsolationTests`).

## 10. Efeitos colaterais e cuidados

- **Testes existentes que montam `RegistrarVendaCommand`**: como o campo é opcional no record, a
  compilação não quebra; mas os testes que esperam sucesso passam a precisar de um funcionário
  ativo quando a regra de obrigatoriedade vale. Revisar a suíte de `RegistrarVendaCommandHandler`
  e `NovaVenda` (atualização mecânica, coberta no plano).
- **`FuncionarioListItem`**: campos novos como opcionais para não tocar os 4 callers atuais.
- **Sem `ExecuteUpdate`** em `Produto`/`Cliente` por causa do token `xmin` — não se aplica aqui,
  mas a regra continua valendo para qualquer ajuste em vendas.
- **Turno "agora"**: usar o fuso de Brasília (`BrasilTimeZone`) e `TimeProvider` (já registrado
  como singleton) para testabilidade.
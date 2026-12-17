# Cliente de portaria e período livre no relatório de vendas

Data: 2026-12-16
Status: aprovado (design revisado em chat)

## Problema

A empresa usa um cliente para representar as vendas de portaria (vendas feitas no balcão/portaria,
não entregues). Hoje esse cliente é um cadastro comum: aparece no meio da lista, não é
diferenciado no relatório e o gestor precisa filtrá-lo manualmente.

Além disso, o relatório de vendas só existe no recorte de mês civil, enquanto a operação precisa
ver o dia e a semana.

## Decisões

| Tema | Decisão |
|---|---|
| Como marcar a portaria | `Empresa.ClientePortariaId` (`Guid?`), escolhido em Configurações → Minha Empresa |
| Filtro no relatório | `FiltroCanalVenda { Todas, Portaria, TeleEntrega }`, default `Todas` |
| Período | `PeriodoRelatorio` (intervalo de datas) com presets Hoje / Últimos 7 dias / Este mês / Personalizado |
| Escopo do período livre | Só o relatório de vendas; estoque/fiado/vasilhames continuam em `PeriodoMes` |
| Semana | Segunda a domingo |
| Termo vazio na busca de cliente | Devolve o cliente de portaria (se configurado); sem portaria, continua vazio |

## Domínio

```csharp
// Empresa
public Guid? ClientePortariaId { get; private set; }
public void DefinirClientePortaria(Guid? clienteId) => ClientePortariaId = clienteId;
```

- **Sem FK e sem navegação**, mesmo padrão de `Funcionario.UsuarioId`: a tabela `Empresas` não é
  filtrada pelo tenant, então "o cliente é desta empresa" é validado no handler contra
  `db.Clientes` (filtrado).
- Método **separado** de `AtualizarDados`: a central (`EditarEmpresaCommandHandler`) chama
  `AtualizarDados` e não conhece o campo; se ele virasse parâmetro opcional, todo save da central
  apagaria a portaria da empresa.
- Migration `ClientePortariaEmpresa`: `ADD COLUMN "ClientePortariaId" uuid NULL` em `Empresas`.
  Nenhuma entidade nova → `FiltrosGlobaisTests` intocado.

## Ordenação "portaria primeiro"

`BuscarClientePorTermoQuery`, `ListarClientesPaginadoQuery` e `ListarClientesQuery` ordenam por
`c.Id == portariaId` (descendente) e depois por nome. Helper único
`Common/Empresas/ClientePortaria.ObterIdAsync(db, empresaId, ct)`.

## Relatório de vendas

```csharp
public enum FiltroCanalVenda { Todas, Portaria, TeleEntrega }

public sealed record ObterRelatorioVendasQuery(
    PeriodoRelatorio Periodo,
    Guid? FuncionarioId = null,
    Guid? ClienteId = null,
    FiltroCanalVenda Canal = FiltroCanalVenda.Todas) : IQuery<RelatorioVendasResult>;
```

- `Portaria` → `v.ClienteId == portariaId`; `TeleEntrega` → `v.ClienteId != portariaId`.
- `Canal != Todas` **sem** portaria configurada lança `InvalidOperationException` com instrução de
  configuração — falha alto em vez de mostrar número errado.
- `VendaDoDia.Dia` passa de `int` (dia do mês) para `DateOnly`: um intervalo pode cruzar meses.
- `ListarVendasPaginadoQuery` ganha `Guid? ClienteIdExcluido` para a tabela individual fechar com
  os cards quando o canal é Tele-entrega.
- `ObterClientePortariaQuery` (tenant-bound, sem exigir admin) alimenta o rótulo da opção na tela.

## `PeriodoRelatorio`

```csharp
public readonly record struct PeriodoRelatorio(DateOnly Inicio, DateOnly Fim) // Fim inclusivo
{
    DateTime InicioUtc;  // ParaUtc(Inicio)
    DateTime FimUtc;     // ParaUtc(Fim.AddDays(1)) — exclusivo
    int Dias;
    string Rotulo;       // "16/12/2026" ou "01/12/2026 – 16/12/2026"
    static PeriodoRelatorio Hoje(DateOnly hoje);
    static PeriodoRelatorio UltimosDias(int dias, DateOnly hoje);
    static PeriodoRelatorio SemanaAtual(DateOnly hoje);   // segunda → domingo
    static PeriodoRelatorio DoMes(int ano, int mes);
}
```

## Tela

`RelatorioVendas.razor` deixa de usar `RelatorioShell` (que continua servindo os outros quatro
relatórios) e ganha header próprio: preset + De/Até (habilitados só em "Personalizado") + canal.

## Testes

| Tipo | Casos |
|---|---|
| `PeriodoRelatorioTests` | FimUtc exclusivo cobre o último dia inteiro; `UltimosDias`; semana seg→dom; `DoMes`; intervalo inválido lança |
| Handler do relatório | canal Portaria só conta a portaria; Tele-entrega exclui; Todas soma; canal sem portaria lança; período cruzando meses agrupa por data |
| Listas/busca | portaria primeiro (integração, Postgres); termo vazio devolve a portaria |
| Config | salvar portaria persiste + audita com o nome; cliente de outra empresa é recusado; limpar portaria funciona |
| Componente | relatório renderiza seletor de período e de canal |

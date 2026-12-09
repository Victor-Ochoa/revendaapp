using Xunit.Sdk;
using Xunit.v3;

// Cada classe de teste desta suíte sobe sua própria instância do Aspire AppHost (com um
// container Postgres real). Rodar essas classes em paralelo sobrecarrega o Docker/CPU do
// ambiente e causa falhas transitórias de conexão — por isso a suíte roda sequencialmente.
//
// xUnit v3 4.x: CollectionBehavior.DisableTestParallelization está obsoleto; o equivalente é
// ParallelizationAttribute com Mode = None (desliga TODA a paralelização da assembly).
[assembly: Parallelization(Mode = ParallelMode.None)]
using FluentValidation;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>Limite da foto em caracteres (~500KB em base64), o mesmo do logo da empresa.</summary>
internal static class LimiteFotoFuncionario
{
    public const int TamanhoMaximoFoto = 700_000;
}

public sealed class CriarFuncionarioCommandValidator : AbstractValidator<CriarFuncionarioCommand>
{
    public CriarFuncionarioCommandValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome do funcionário.").MaximumLength(150);
        RuleFor(x => x.Cargo).NotEmpty().WithMessage("Informe o cargo do funcionário.").MaximumLength(100);
        RuleFor(x => x.Descricao).MaximumLength(500);
        RuleFor(x => x.Foto)
            .Must(f => f is null || f.Length <= LimiteFotoFuncionario.TamanhoMaximoFoto)
            .WithMessage("A foto deve ter no máximo ~500KB.");
        RuleFor(x => x).Must(x => x.HoraInicioTurno is null == x.HoraFimTurno is null)
            .WithMessage("Informe o início e o fim do turno, ou nenhum dos dois.");
        RuleFor(x => x).Must(x => x.HoraInicioTurno is null || x.HoraInicioTurno != x.HoraFimTurno)
            .WithMessage("O início e o fim do turno não podem ser iguais.");
    }
}

public sealed class EditarFuncionarioCommandValidator : AbstractValidator<EditarFuncionarioCommand>
{
    public EditarFuncionarioCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome do funcionário.").MaximumLength(150);
        RuleFor(x => x.Cargo).NotEmpty().WithMessage("Informe o cargo do funcionário.").MaximumLength(100);
        RuleFor(x => x.Descricao).MaximumLength(500);
        RuleFor(x => x.Foto)
            .Must(f => f is null || f.Length <= LimiteFotoFuncionario.TamanhoMaximoFoto)
            .WithMessage("A foto deve ter no máximo ~500KB.");
        RuleFor(x => x).Must(x => x.HoraInicioTurno is null == x.HoraFimTurno is null)
            .WithMessage("Informe o início e o fim do turno, ou nenhum dos dois.");
        RuleFor(x => x).Must(x => x.HoraInicioTurno is null || x.HoraInicioTurno != x.HoraFimTurno)
            .WithMessage("O início e o fim do turno não podem ser iguais.");
    }
}
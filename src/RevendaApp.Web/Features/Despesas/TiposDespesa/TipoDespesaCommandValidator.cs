using FluentValidation;

namespace RevendaApp.Web.Features.Despesas.TiposDespesa;

public sealed class CriarTipoDespesaCommandValidator : AbstractValidator<CriarTipoDespesaCommand>
{
    public CriarTipoDespesaCommandValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome do tipo de despesa.").MaximumLength(120);
        RuleFor(x => x.Vinculo).IsInEnum();
    }
}

public sealed class EditarTipoDespesaCommandValidator : AbstractValidator<EditarTipoDespesaCommand>
{
    public EditarTipoDespesaCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome do tipo de despesa.").MaximumLength(120);
        RuleFor(x => x.Vinculo).IsInEnum();
    }
}
using System.ComponentModel;

namespace Desic.Application.Common.Models;

[Description("Each property that has a value is a filter. You only get items that match all of them.")]
public abstract record Filter;

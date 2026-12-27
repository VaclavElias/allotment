global using Microsoft.EntityFrameworkCore;
global using Microsoft.Extensions.DependencyInjection;
global using Allotment.Core;
global using Allotment.Domain;
global using Allotment.Services;
global using Allotment.Tests.Database;

// xUnit has a Record of its own, for a call that is expected to throw: here the word is the domain's.
global using Record = Allotment.Domain.Record;
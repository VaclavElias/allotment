using System.Diagnostics.CodeAnalysis;

// NDepend's issues that are accepted, each with its reason. A target is "Assembly:Type", so the suppressions
// for every project are kept in this one file. They are compiled in only with the CODE_ANALYSIS symbol,
// which Allotment.Web.csproj defines.

// The files of Allotment.Core and of Allotment.Services are grouped in folders by area and keep each project's
// one namespace: the records and the plan need each other, and a namespace for each folder would be reported as a cycle.
[assembly: SuppressMessage("NDepend", "ND2105:TypesDeclaredInTheSameNamespaceShouldHaveTheirSourceFilesStoredInTheSameDirectory", Scope = "namespace", Target = "Allotment.Core:Allotment.Core", Justification = "Folders by area with one namespace: a namespace for each folder would make a cycle.")]
[assembly: SuppressMessage("NDepend", "ND2105:TypesDeclaredInTheSameNamespaceShouldHaveTheirSourceFilesStoredInTheSameDirectory", Scope = "namespace", Target = "Allotment.Services:Allotment.Services", Justification = "Folders by area with one namespace: a namespace for each folder would make a cycle.")]
// A constant of one project is used by another, and the projects are always built and shipped together,
// so a changed value cannot be left behind in an assembly that was not recompiled.
[assembly: SuppressMessage("NDepend", "ND1804:AvoidPubliclyVisibleConstantFields", Scope = "deep", Target = "Allotment.Domain:", Justification = "The assemblies are always built and shipped together.")]
[assembly: SuppressMessage("NDepend", "ND1804:AvoidPubliclyVisibleConstantFields", Scope = "deep", Target = "Allotment.Core:", Justification = "The assemblies are always built and shipped together.")]
[assembly: SuppressMessage("NDepend", "ND1804:AvoidPubliclyVisibleConstantFields", Scope = "deep", Target = "Allotment.Infrastructure:", Justification = "The assemblies are always built and shipped together.")]
[assembly: SuppressMessage("NDepend", "ND1804:AvoidPubliclyVisibleConstantFields", Scope = "deep", Target = "Allotment.Services:", Justification = "The assemblies are always built and shipped together.")]
[assembly: SuppressMessage("NDepend", "ND1804:AvoidPubliclyVisibleConstantFields", Scope = "deep", Target = "Allotment.Web:", Justification = "The assemblies are always built and shipped together.")]

// An avatar's address is stored and shown as the text the provider sent, and a return address is a path on this site.
[assembly: SuppressMessage("NDepend", "ND2209:UriFieldsShouldBeOfTypeSystemUri", Scope = "deep", Target = "Allotment.Domain:Allotment.Domain.User", Justification = "The address is stored as text in a column and never parsed.")]
[assembly: SuppressMessage("NDepend", "ND2209:UriFieldsShouldBeOfTypeSystemUri", Scope = "deep", Target = "Allotment.Core:Allotment.Core.ExternalLogin", Justification = "The address is passed on as the provider sent it and never parsed.")]
[assembly: SuppressMessage("NDepend", "ND2209:UriFieldsShouldBeOfTypeSystemUri", Scope = "deep", Target = "Allotment.Web:Allotment.Web.Components.Pages.Welcome", Justification = "A return address is a path on this site, checked by LocalUrlOrOverview.")]

[assembly: SuppressMessage("NDepend", "ND1207:NonStaticClassesShouldBeInstantiatedOrTurnedToStatic", Target = "Allotment.Infrastructure:Allotment.Infrastructure.UtcDateTimeConverter", Justification = "EF Core creates it from its type, given to HaveConversion.")]
[assembly: SuppressMessage("NDepend", "ND1207:NonStaticClassesShouldBeInstantiatedOrTurnedToStatic", Target = "Allotment.Infrastructure:Allotment.Infrastructure.MonthConverter", Justification = "EF Core creates it from its type, given to HaveConversion.")]

// Each of these has one user and stays in a file of its own: the demo's content beside the service that stores
// it, the plan as the projection loads it, the rule that moves a planned line's version when its shares
// change, and the examples of searches the Records tab shows. The handler that tells a circuit's services
// who they work for is Blazor's to create, from its registration.
[assembly: SuppressMessage("NDepend", "ND1803:TypesThatCouldBeDeclaredAsPrivateNestedInAParentType", Target = "Allotment.Web:Allotment.Web.Authentication.CurrentUserCircuitHandler", Justification = "One type per file: the handler stays apart from AuthenticationExtensions, which only registers it.")]
[assembly: SuppressMessage("NDepend", "ND1803:TypesThatCouldBeDeclaredAsPrivateNestedInAParentType", Target = "Allotment.Web:Allotment.Web.Components.Shared.RecordSearchExamples", Justification = "One type per file: the examples stay apart from PoolRecords, their only user, which is large already.")]
[assembly: SuppressMessage("NDepend", "ND1803:TypesThatCouldBeDeclaredAsPrivateNestedInAParentType", Target = "Allotment.Services:Allotment.Services.DemoContent", Justification = "One type per file: the content stays apart from DemoService, its only user.")]
[assembly: SuppressMessage("NDepend", "ND1803:TypesThatCouldBeDeclaredAsPrivateNestedInAParentType", Target = "Allotment.Services:Allotment.Services.LoadedPlan", Justification = "One type per file: the loading of the plan stays apart from ProjectionQueries, its only user, which is large already.")]
[assembly: SuppressMessage("NDepend", "ND1803:TypesThatCouldBeDeclaredAsPrivateNestedInAParentType", Target = "Allotment.Services:Allotment.Services.LineVersion", Justification = "One type per file: the rule of a line's version stays apart from UserData, its only user.")]

// The rule of who sees a row and who changes it is said once for each kind of row, under one name, so a
// service starts every query the same way whatever it reads.
[assembly: SuppressMessage("NDepend", "ND1005:AvoidMethodsWithTooManyOverloads", Scope = "deep", Target = "Allotment.Services:Allotment.Services.Access", Justification = "One name for the rule of access, with an overload for each kind of row it is said of.")]

// The parts of a pool page's address, each as Blazor hands it to the page from the query. They are named
// at the one call, and a parameter object would only be filled there to be read here.
[assembly: SuppressMessage("NDepend", "ND1004:AvoidMethodsWithTooManyParameters", Scope = "deep", Target = "Allotment.Core:Allotment.Core.PoolAddress", Justification = "Read takes the parts of an address as the page is handed them, each optional and named.")]

// The page of the exchange rates is called what its address is. No file of the web project imports the
// namespace of the same name, so the two never meet.
[assembly: SuppressMessage("NDepend", "ND2014:AvoidNamingTypesAndNamespacesWithTheSameIdentifier", Target = "Allotment.Web:Allotment.Web.Components.Pages.Rates", Justification = "The page is named after its address; Allotment.Infrastructure.Rates is imported by no file of the web project.")]
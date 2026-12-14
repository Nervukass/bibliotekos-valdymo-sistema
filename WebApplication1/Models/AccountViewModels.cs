using System.ComponentModel.DataAnnotations;
namespace WebApplication1.Models;
public sealed class RegisterViewModel { [Required] public string FirstName {get;set;}=""; [Required] public string LastName {get;set;}=""; [Required,EmailAddress] public string Email {get;set;}=""; [Phone] public string? PhoneNumber {get;set;} public string? Address {get;set;} [Required,DataType(DataType.Password)] public string Password {get;set;}=""; [Required,DataType(DataType.Password),Compare(nameof(Password))] public string ConfirmPassword {get;set;}=""; [Required] public string Role {get;set;}=LibraryRoles.Client; public string? InvitationCode {get;set;} }
public sealed class LoginViewModel { [Required,EmailAddress] public string Email {get;set;}=""; [Required,DataType(DataType.Password)] public string Password {get;set;}=""; [Required] public string Role {get;set;}=LibraryRoles.Client; public string? ReturnUrl {get;set;} }

public sealed class ProfileViewModel
{
    [Required(ErrorMessage = "Įveskite vardą."), StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Įveskite pavardę."), StringLength(100)]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Įveskite el. paštą."), EmailAddress(ErrorMessage = "Įveskite teisingą el. pašto adresą."), StringLength(256)]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Įveskite teisingą telefono numerį."), StringLength(30)]
    public string? PhoneNumber { get; set; }

    [StringLength(30)]
    public string? Gender { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }
}

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Įveskite dabartinį slaptažodį."), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Įveskite naują slaptažodį."), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Pakartokite naują slaptažodį."), DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Slaptažodžiai nesutampa.")]
    public string ConfirmNewPassword { get; set; } = "";
}

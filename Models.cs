using System;
using System.Collections.Generic;

namespace App1
{

    public class UserAccount
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }


    public class UserData
    {
        public string Username { get; set; } = string.Empty;

        public List<HistorialItem> Registros { get; set; } = new();
    }

 
    public class HistorialItem
    {
       
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Categoria { get; set; } = string.Empty;   
        public string Ejercicio { get; set; } = string.Empty;   
        public double Peso { get; set; }                   
        public int Reps { get; set; }                  
        public int Series { get; set; } = 1;              
        public DateTime Fecha { get; set; }

        
        public string Display =>
            $"{Fecha:dd/MM/yyyy}  •  {Peso} kg  ×  {Reps} reps  ×  {Series} series";
    }


    public class GrupoEjercicios
    {
        public string Categoria { get; set; } = string.Empty;
        public List<HistorialItem> Items { get; set; } = new();
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Compilador
{
    public class EntradaSimbolo
    {
        public string Nombre { get; set; }
        public string Tipo { get; set; }  // "INT" o "FLOAT"
        public int Linea { get; set; }  // línea donde fue declarada

        public EntradaSimbolo(string nombre, string tipo, int linea)
        {
            Nombre = nombre;
            Tipo = tipo;
            Linea = linea;
        }

        public override string ToString()
        {
            return $"  Nombre: {Nombre} | Tipo: {Tipo} | Línea: {Linea}";
        }
    }

    // Analizador Semántico

    public class AnalizadorSemantico
    {
        public Dictionary<string, EntradaSimbolo> TablaSimbolos { get; private set; }
            = new Dictionary<string, EntradaSimbolo>();

        public List<string> Errores { get; private set; }
            = new List<string>();

        private readonly HashSet<string> _tiposValidos = new HashSet<string> { "INT", "FLOAT" };

        // Entrada Principal
        public void Analizar(List<Token> tokens)
        {
            TablaSimbolos.Clear();
            Errores.Clear();

            // Filtrar comentarios
            var tkns = tokens.Where(t => t.Tipo != "COMENTARIO").ToList();

            if (tkns.Count == 0)
            {
                Errores.Add("No hay tokens para analizar.");
                return;
            }

            // Pasada 1: registrar declaraciones VAR
            RegistrarDeclaraciones(tkns);

            // Pasada 2: validar usos dentro del cuerpo
            ValidarUsos(tkns);
        }

        // Pasada 1 — Registrar variables de la sección VAR
        private void RegistrarDeclaraciones(List<Token> tkns)
        {
            int i = 0;

            // Buscar VAR
            while (i < tkns.Count && tkns[i].Lexema.ToUpper() != "VAR")
                i++;

            if (i >= tkns.Count) return; // no hay sección VAR

            i++; // consumir VAR

            // Procesar hasta BEGIN
            while (i < tkns.Count && tkns[i].Lexema.ToUpper() != "BEGIN")
            {
                if (tkns[i].Tipo != "ID") { i++; continue; }

                // Recolectar identificadores
                var nombresDeclarados = new List<Token>();
                nombresDeclarados.Add(tkns[i]);
                i++;

                // Más IDs separados por coma
                while (i < tkns.Count && tkns[i].Lexema == ",")
                {
                    i++; // consumir ','
                    if (i < tkns.Count && tkns[i].Tipo == "ID")
                    {
                        nombresDeclarados.Add(tkns[i]);
                        i++;
                    }
                }

                // Consumir ':'
                if (i < tkns.Count && tkns[i].Lexema == ":")
                    i++;

                // Leer tipo
                if (i < tkns.Count)
                {
                    string tipo = tkns[i].Lexema.ToUpper();

                    // Regla 3: solo INT o FLOAT son válidos
                    if (!_tiposValidos.Contains(tipo))
                    {
                        Errores.Add($"Error semántico en línea {tkns[i].Linea}: " +
                                    $"Tipo '{tipo}' no válido. Solo se permiten INT o FLOAT.");
                    }
                    else
                    {
                        // Registrar cada variable
                        foreach (var t in nombresDeclarados)
                        {
                            string clave = t.Lexema.ToLower();

                            if (TablaSimbolos.ContainsKey(clave))
                            {
                                Errores.Add($"Error semántico en línea {t.Linea}: " +
                                            $"La variable '{t.Lexema}' ya fue declarada " +
                                            $"(línea {TablaSimbolos[clave].Linea}).");
                            }
                            else
                            {
                                TablaSimbolos[clave] = new EntradaSimbolo(t.Lexema, tipo, t.Linea);
                            }
                        }
                    }

                    i++; // consumir tipo
                }

                // Consumir ';'
                if (i < tkns.Count && tkns[i].Lexema == ";")
                    i++;
            }
        }

        // ─────────────────────────────────────────────────────────────
        // PASADA 2 — Validar usos dentro de BEGIN...END
        // ─────────────────────────────────────────────────────────────
        private void ValidarUsos(List<Token> tkns)
        {
            int i = 0;

            // Buscar BEGIN
            while (i < tkns.Count && tkns[i].Lexema.ToUpper() != "BEGIN")
                i++;

            if (i >= tkns.Count) return;

            i++; // consumir BEGIN

            while (i < tkns.Count && tkns[i].Lexema.ToUpper() != "END")
            {
                // Detectar asignación: ID :=
                if (tkns[i].Tipo == "ID" &&
                    i + 1 < tkns.Count &&
                    tkns[i + 1].Lexema == ":=")
                {
                    string nombreVar = tkns[i].Lexema;
                    string clave = nombreVar.ToLower();
                    int linea = tkns[i].Linea;

                    // Regla 1: variable debe estar declarada
                    if (!TablaSimbolos.ContainsKey(clave))
                    {
                        Errores.Add($"Error semántico en línea {linea}: " +
                                    $"La variable '{nombreVar}' no fue declarada.");
                        i += 2;
                        continue;
                    }

                    string tipoDeclared = TablaSimbolos[clave].Tipo;
                    i += 2; // consumir ID y :=

                    // Regla 2: verificar tipo del valor asignado
                    if (i < tkns.Count)
                    {
                        string tipoValor = InferirTipo(tkns[i]);

                        if (tipoValor != null && tipoValor != tipoDeclared)
                        {
                            // FLOAT puede recibir INT (promoción implícita)
                            bool compatible = tipoDeclared == "FLOAT" && tipoValor == "INT";

                            if (!compatible)
                            {
                                Errores.Add($"Error semántico en línea {linea}: " +
                                            $"Tipo incompatible en '{nombreVar}'. " +
                                            $"Declarada como {tipoDeclared}, " +
                                            $"pero se asigna un valor de tipo {tipoValor}.");
                            }
                        }
                    }
                }
                else
                {
                    // Validar cualquier ID usado en expresiones / WRITE
                    if (tkns[i].Tipo == "ID")
                    {
                        string clave = tkns[i].Lexema.ToLower();

                        // Ignorar si viene después de PROGRAM o PROCEDURE
                        bool esNombreEspecial = i > 0 &&
                            (tkns[i - 1].Lexema.ToUpper() == "PROGRAM" ||
                             tkns[i - 1].Lexema.ToUpper() == "PROCEDURE");

                        if (!esNombreEspecial && !TablaSimbolos.ContainsKey(clave))
                        {
                            Errores.Add($"Error semántico en línea {tkns[i].Linea}: " +
                                        $"La variable '{tkns[i].Lexema}' no fue declarada.");
                        }
                    }

                    i++;
                }
            }
        }

        // ─────────────────────────────────────────────────────────────
        // Inferir tipo de un token
        // ─────────────────────────────────────────────────────────────
        private string InferirTipo(Token t)
        {
            if (t.Tipo == "ENTERO") return "INT";
            if (t.Tipo == "REAL") return "FLOAT";

            if (t.Tipo == "ID")
            {
                string clave = t.Lexema.ToLower();
                if (TablaSimbolos.ContainsKey(clave))
                    return TablaSimbolos[clave].Tipo;
            }

            return null;
        }
    }
}

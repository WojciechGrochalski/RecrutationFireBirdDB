using FirebirdSql.Data.FirebirdClient;
namespace DbMetaTool;

public static class Program
{
    // Przykładowe wywołania:
    // DbMetaTool build-db --db-dir "C:\db\fb5" --scripts-dir "C:\scripts"
    // DbMetaTool export-scripts --connection-string "..." --output-dir "C:\out"
    // DbMetaTool update-db --connection-string "..." --scripts-dir "C:\scripts"
    public static int Main(string[] args)
    { 
        if (args.Length == 0)
        {
            Console.WriteLine("Użycie:");
            Console.WriteLine("  build-db --db-dir <ścieżka> --scripts-dir <ścieżka>");
            Console.WriteLine("  export-scripts --connection-string <connStr> --output-dir <ścieżka>");
            Console.WriteLine("  update-db --connection-string <connStr> --scripts-dir <ścieżka>");
            return 1;
        }

        try
        {
            var command = args[0].ToLowerInvariant();

            switch (command)
            {
                case "build-db":
                    {
                        string dbDir = GetArgValue(args, "--db-dir");
                        string scriptsDir = GetArgValue(args, "--scripts-dir");

                        BuildDatabase(dbDir, scriptsDir);
                        Console.WriteLine("Baza danych została zbudowana pomyślnie.");
                        return 0;
                    }

                case "export-scripts":
                    {
                        string connStr = GetArgValue(args, "--connection-string");
                        string outputDir = GetArgValue(args, "--output-dir");

                        ExportScripts(connStr, outputDir);
                        Console.WriteLine("Skrypty zostały wyeksportowane pomyślnie.");
                        return 0;
                    }

                case "update-db":
                    {
                        string connStr = GetArgValue(args, "--connection-string");
                        string scriptsDir = GetArgValue(args, "--scripts-dir");

                        UpdateDatabase(connStr, scriptsDir);
                        Console.WriteLine("Baza danych została zaktualizowana pomyślnie.");
                        return 0;
                    }

                default:
                    Console.WriteLine($"Nieznane polecenie: {command}");
                    return 1;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Błąd: " + ex.Message);
            return -1;
        }
    }

    private static string GetArgValue(string[] args, string name)
    {
        int idx = Array.IndexOf(args, name);
        if (idx == -1 || idx + 1 >= args.Length)
            throw new ArgumentException($"Brak wymaganego parametru {name}");
        return args[idx + 1];
    }

    /// <summary>
    /// Buduje nową bazę danych Firebird 5.0 na podstawie skryptów.
    /// </summary>
    public static void BuildDatabase(string databaseDirectory, string scriptsDirectory)
    {
        // TODO:
        // 1) Utwórz pustą bazę danych FB 5.0 w katalogu databaseDirectory.
        // 2) Wczytaj i wykonaj kolejno skrypty z katalogu scriptsDirectory
        //    (tylko domeny, tabele, procedury).
        // 3) Obsłuż błędy i wyświetl raport.

        Directory.CreateDirectory(databaseDirectory);

        // Ścieżka docelowej bazy
        string dbPath = Path.Combine(databaseDirectory, "database.fdb");

        // 🔹 1. Tworzenie pustej bazy Firebird
        var csb = new FbConnectionStringBuilder
        {
            Database = @$"localhost:{dbPath}", 
            UserID = "SYSDBA",
            Password = "test123",
            Charset = "UTF8",
            ServerType = FbServerType.Default  
        };

        if (File.Exists(dbPath))
        {
            Console.WriteLine("Plik bazy istnieje – zostanie usunięty i stworzony ponownie.");
            File.Delete(dbPath);
        }

        Console.WriteLine("Tworzenie bazy danych...");
        try
        {
            FbConnection.CreateDatabase(csb.ToString(), 4096, true);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: {ex.Message}");
        }

        // 🔹 2. Wczytanie skryptów SQL
        var sqlFiles = Directory.GetFiles(scriptsDirectory, "*.sql", SearchOption.AllDirectories);

        // Kolejność: domeny → tabele → procedury → reszta
        var domainScripts = sqlFiles.Where(f => f.Contains("domain", StringComparison.OrdinalIgnoreCase)).ToList();
        var tableScripts = sqlFiles.Where(f => f.Contains("table", StringComparison.OrdinalIgnoreCase)).ToList();
        var procScripts = sqlFiles.Where(f => f.Contains("proc", StringComparison.OrdinalIgnoreCase)).ToList();
        var otherScripts = sqlFiles.Except(domainScripts.Concat(tableScripts).Concat(procScripts)).ToList();

        var executionOrder = domainScripts.Concat(tableScripts).Concat(procScripts).Concat(otherScripts).ToList();

        Console.WriteLine($"Znaleziono {executionOrder.Count} plików SQL.");

        using var con = new FbConnection(csb.ToString());
        con.Open();

        int executed = 0;
        var logPath = Path.Combine(databaseDirectory, "build-log.txt");
        using var log = new StreamWriter(logPath);

        foreach (string file in executionOrder)
        {

            string sql = File.ReadAllText(file);
            IEnumerable<string> commands = [];
            if (file.Contains("proc"))
            {
                commands = [sql];
            }
            else
            {
                commands = sql
                  .Split(';', StringSplitOptions.RemoveEmptyEntries)
                  .Select(c => c.Trim())
                  .Where(c => !string.IsNullOrEmpty(c) && !c.StartsWith("--"));
            }

            try
            {
                foreach (var command in commands)
                {
                    using var cmd = new FbCommand(command + ";", con);
                    cmd.ExecuteNonQuery();
                }

                executed++;

                Console.WriteLine($"Wykonano: {Path.GetFileName(file)}");
                log.WriteLine($"OK: {file}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Błąd w {Path.GetFileName(file)}");
                Console.WriteLine(ex.Message);
                log.WriteLine($"ERROR: {file} → {ex.Message}");
            }
        }

        Console.WriteLine($"\nZakończono! Wykonano poprawnie {executed}/{executionOrder.Count} skryptów.");
        Console.WriteLine($"Log błędów: {logPath}");

    }

    /// <summary>
    /// Generuje skrypty metadanych z istniejącej bazy danych Firebird 5.0.
    /// </summary>
    public static void ExportScripts(string connectionString, string outputDirectory)
    {
        // TODO:
        // 1) Połącz się z bazą danych przy użyciu connectionString.
        // 2) Pobierz metadane domen, tabel (z kolumnami) i procedur.
        // 3) Wygeneruj pliki .sql / .json / .txt w outputDirectory.
        // ───────────────────────────────────────────────
        // Pobranie metadanych tabel + kolumn
        // ───────────────────────────────────────────────

        Directory.CreateDirectory(outputDirectory);

        using var con = new FbConnection(connectionString);
        con.Open();



        // ──────────────────────────────
        // 1️⃣ Domeny
        // ──────────────────────────────
        var domains = new List<DomainInfo>();
        string domainSql = @"
        SELECT
            RDB$FIELD_NAME AS DomainName,
            RDB$FIELD_TYPE AS FieldType,
            RDB$FIELD_SUB_TYPE AS SubType,
            RDB$FIELD_LENGTH AS Length,
            RDB$FIELD_SCALE AS Scale,
            RDB$NULL_FLAG AS NotNull,
            RDB$DEFAULT_SOURCE AS DefaultValue
        FROM RDB$FIELDS
        WHERE RDB$SYSTEM_FLAG = 0 
        AND RDB$FIELD_NAME NOT LIKE 'RDB$%' 
        ORDER BY RDB$FIELD_NAME;
    ";

        using (var cmd = new FbCommand(domainSql, con))
        using (var reader = cmd.ExecuteReader())
        {

            while (reader.Read())
            {
                int fieldTypeCode = Convert.ToInt32(reader["FieldType"]);

                string fieldTypeName = fieldTypeCode switch
                {
                    7 => "SMALLINT",
                    8 => "INTEGER",
                    9 => "QUAD",
                    10 => "FLOAT",
                    11 => "D_FLOAT",
                    12 => "DATE",
                    13 => "TIME",
                    14 => "CHAR",
                    16 => "BIGINT",
                    27 => "DOUBLE PRECISION",
                    35 => "TIMESTAMP",
                    37 => "VARCHAR",
                    261 => "BLOB",
                    _ => "UNKNOWN"
                };
                if (fieldTypeName.Equals("VARCHAR", StringComparison.OrdinalIgnoreCase) ||
                     fieldTypeName.Equals("CHAR", StringComparison.OrdinalIgnoreCase))
                {
                    var length = reader["Length"] != DBNull.Value ? Convert.ToInt32(reader["Length"]) : 0;
                    fieldTypeName += $"({length})";
                }

                string defaultValue = reader["DefaultValue"]?.ToString()?.Trim();

                // jeśli nie jest null i nie zaczyna się od "DEFAULT", dopisz DEFAULT
                if (!string.IsNullOrEmpty(defaultValue))
                {
                    if (!defaultValue.StartsWith("DEFAULT", StringComparison.OrdinalIgnoreCase))
                        defaultValue = "DEFAULT " + defaultValue;
                }
                else
                {
                    defaultValue = null;
                }

                // dodaj domenę do listy
                domains.Add(new DomainInfo
                {
                    Name = reader["DomainName"].ToString().Trim(),
                    FieldType = fieldTypeName,          // już z długością jeśli VARCHAR/CHAR
                    SubType = reader["SubType"].ToString().Trim(),
                    Length = reader["Length"].ToString().Trim(),
                    Scale = reader["Scale"].ToString().Trim(),
                    NotNull = reader["NotNull"] != DBNull.Value && Convert.ToInt32(reader["NotNull"]) == 1,
                    DefaultValue = defaultValue
                });
            }
        }

        // ──────────────────────────────
        // 2️⃣ Tabele i kolumny
        // ──────────────────────────────
        var tables = new List<TableInfo>();
        string tableSql = @"
            SELECT 
                r.RDB$RELATION_NAME AS TableName,
                f.RDB$FIELD_NAME AS ColumnName,
                f.RDB$FIELD_SOURCE,
                f.RDB$NULL_FLAG AS NotNull,
                d.RDB$DEFAULT_SOURCE AS DefaultValue,
                d.RDB$FIELD_TYPE AS FieldType,
                d.RDB$FIELD_SUB_TYPE AS SubType,
                d.RDB$FIELD_LENGTH AS Length,
                d.RDB$FIELD_SCALE AS Scale
            FROM RDB$RELATIONS r
            JOIN RDB$RELATION_FIELDS f ON f.RDB$RELATION_NAME = r.RDB$RELATION_NAME
            LEFT JOIN RDB$FIELDS d ON d.RDB$FIELD_NAME = f.RDB$FIELD_SOURCE
            WHERE r.RDB$SYSTEM_FLAG = 0
            ORDER BY r.RDB$RELATION_NAME, f.RDB$FIELD_POSITION;
        ";

        using (var cmd = new FbCommand(tableSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                string defaultValue = reader["DefaultValue"]?.ToString()?.Trim();

                // jeśli nie jest null i nie zaczyna się od "DEFAULT", dopisz DEFAULT
                if (!string.IsNullOrEmpty(defaultValue))
                {
                    if (!defaultValue.StartsWith("DEFAULT", StringComparison.OrdinalIgnoreCase))
                        defaultValue = "DEFAULT " + defaultValue;
                }
                else
                {
                    defaultValue = null;
                }

                string fieldSource = reader["RDB$FIELD_SOURCE"]?.ToString()?.Trim();
                string dataType;
                if (!string.IsNullOrEmpty(fieldSource) && !fieldSource.StartsWith("RDB$"))
                {
                    // użyj nazwy domeny
                    dataType = fieldSource;
                }
                else
                {
                    // użyj mapowania kodu typu
                    int code = Convert.ToInt32(reader["FieldType"]);
                    dataType = code switch
                    {
                        7 => "SMALLINT",
                        8 => "INTEGER",
                        10 => "FLOAT",
                        12 => "DATE",
                        13 => "TIME",
                        14 => "CHAR",
                        16 => "BIGINT",
                        27 => "DOUBLE PRECISION",
                        35 => "TIMESTAMP",
                        37 => "VARCHAR",
                        261 => "BLOB",
                        _ => "UNKNOWN"
                    };

                    // jeśli VARCHAR/CHAR, dodaj długość
                    if (dataType == "VARCHAR" || dataType == "CHAR")
                    {
                        int len = Convert.ToInt32(reader["Length"]);
                        dataType += $"({len})";
                    }
                }

                string fieldTypeName;
                if (!string.IsNullOrEmpty(fieldSource) && !fieldSource.StartsWith("RDB$"))
                {
                    fieldTypeName = fieldSource; // użyj nazwy domeny
                }
                else
                {
                    int fieldTypeCode = Convert.ToInt32(reader["FieldType"]);
                    int fieldScale = reader["Scale"] != DBNull.Value ? Convert.ToInt32(reader["Scale"]) : 0;
                    int fieldLength = reader["Length"] != DBNull.Value ? Convert.ToInt32(reader["Length"]) : 0;

                    fieldTypeName = fieldTypeCode switch
                    {
                        7 => fieldScale < 0 ? $"DECIMAL({fieldLength},{Math.Abs(fieldScale)})" : "SMALLINT",
                        8 => fieldScale < 0 ? $"DECIMAL({fieldLength},{Math.Abs(fieldScale)})" : "INTEGER",
                        10 => "FLOAT",
                        12 => "DATE",
                        13 => "TIME",
                        14 => fieldLength > 0 ? $"CHAR({fieldLength})" : "CHAR",
                        16 => fieldScale < 0 ? $"DECIMAL({fieldLength},{Math.Abs(fieldScale)})" : "BIGINT",
                        27 => "DOUBLE PRECISION",
                        35 => "TIMESTAMP",
                        37 => $"VARCHAR({fieldLength})",
                        261 => "BLOB",
                        _ => "UNKNOWN"
                    };
                }

                string tableName = reader["TableName"].ToString().Trim();
                var tbl = tables.FirstOrDefault(t => t.Name == tableName);
                if (tbl == null)
                {
                    tbl = new TableInfo { Name = tableName };
                    tables.Add(tbl);
                }

                tbl.Columns.Add(new ColumnInfo
                {
                    Name = reader["ColumnName"].ToString().Trim(),
                    DataType = fieldTypeName,
                    NotNull = reader["NotNull"] != DBNull.Value && Convert.ToInt32(reader["NotNull"]) == 1,
                    DefaultValue = defaultValue
                });
            }
        }

        // ──────────────────────────────
        // 4️⃣ Generowanie plików SQL
        // ──────────────────────────────
        string sqlFilePath = Path.Combine(outputDirectory, "metadata.sql");
        using (var sw = new StreamWriter(sqlFilePath))
        {
            // Domeny
            foreach (var d in domains)
            {
                sw.Write($"CREATE DOMAIN {d.Name} AS {d.FieldType}");

                if (!string.IsNullOrEmpty(d.DefaultValue))
                    sw.Write($" {d.DefaultValue}"); // tu nie dodajemy DEFAULT ręcznie

                if (d.NotNull)
                    sw.Write(" NOT NULL");

                sw.WriteLine(";");
            }
            sw.WriteLine();

            // Tabele
            foreach (var t in tables)
            {
                sw.WriteLine($"CREATE TABLE {t.Name} (");
                for (int i = 0; i < t.Columns.Count; i++)
                {
                    var c = t.Columns[i];
                    string comma = i < t.Columns.Count - 1 ? "," : "";

                    sw.Write($"    {c.Name} {c.DataType}");

                    // używamy dokładnie tego, co jest w c.DefaultValue
                    if (!string.IsNullOrEmpty(c.DefaultValue))
                        sw.Write($" {c.DefaultValue}");

                    if (c.NotNull)
                        sw.Write(" NOT NULL");

                    sw.WriteLine(comma);
                }
                sw.WriteLine(");");
                sw.WriteLine();
            }
        }

        Console.WriteLine($"Plik metadata.sql zapisany w {sqlFilePath}");

        // ──────────────────────────────
        // 5️⃣ Generowanie danych INSERT do 030_data.sql
        // ──────────────────────────────
        string dataFilePath = Path.Combine(outputDirectory, "030_data.sql");
        using (var swData = new StreamWriter(dataFilePath))
        {
            foreach (var table in tables)
            {
                string selectSql = $"SELECT * FROM {table.Name}";
                using var cmd = new FbCommand(selectSql, con);
                using var reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    var columns = new List<string>();
                    var values = new List<string>();

                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        columns.Add(reader.GetName(i).Trim());

                        var val = reader.GetValue(i);
                        if (val == DBNull.Value)
                            values.Add("NULL");
                        else if (val is string || val is char)
                            values.Add($"'{val.ToString().Replace("'", "''")}'");
                        else if (val is bool b)
                            values.Add(b ? "1" : "0");
                        else if (val is DateTime dt)
                            values.Add($"'{dt:yyyy-MM-dd HH:mm:ss}'");
                        else
                            values.Add(val.ToString());
                    }

                    string insert = $"INSERT INTO {table.Name} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)});";
                    swData.WriteLine(insert);
                }

                swData.WriteLine();
            }
        }

        Console.WriteLine($"Plik 030_data.sql zapisany w {dataFilePath}");
    }

    /// <summary>
    /// Aktualizuje istniejącą bazę danych Firebird 5.0 na podstawie skryptów.
    /// </summary>
    public static void UpdateDatabase(string connectionString, string scriptsDirectory)
    {
        // TODO:
        // 1) Połącz się z bazą danych przy użyciu connectionString.
        // 2) Wykonaj skrypty z katalogu scriptsDirectory (tylko obsługiwane elementy).
        // 3) Zadbaj o poprawną kolejność i bezpieczeństwo zmian.
        if (!Directory.Exists(scriptsDirectory))
        {
            throw new DirectoryNotFoundException($"Katalog ze skryptami nie istnieje: {scriptsDirectory}");
        }

        Console.WriteLine("Tworzenie bazy danych...");
        try
        {
            FbConnection.CreateDatabase(connectionString, 4096, true);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: {ex.Message}");
        }

        using var con = new FbConnection(connectionString);
        con.Open();



        // Kolejność wykonywania skryptów: domeny -> tabele -> procedury -> dane
        var sqlFiles = Directory.GetFiles(scriptsDirectory, "*.sql", SearchOption.AllDirectories);

        // Kolejność: domeny → tabele → procedury → reszta
        var metadata = sqlFiles.Where(f => f.Contains("metadata", StringComparison.OrdinalIgnoreCase)).ToList();
        var otherScripts = sqlFiles.Except(metadata).ToList();

        var executionOrder = metadata.Concat(otherScripts).ToList();

        foreach (var file in executionOrder)
        {
            var filePath = Path.Combine(scriptsDirectory, file);
            if (!File.Exists(filePath))
            {
                Console.WriteLine($"Pomijam brakujący plik: {file}");
                continue;
            }

            string script = File.ReadAllText(filePath);


            var commands = script
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(c => c.Trim())
                .Where(c => !string.IsNullOrEmpty(c));

            foreach (var command in commands)
            {
                try
                {
                    using var cmd = new FbCommand(command + ";", con);
                    cmd.ExecuteNonQuery();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }

            }
            Console.WriteLine($"Wykonano: {Path.GetFileName(file)}");

        }

        Console.WriteLine("Aktualizacja bazy danych zakończona.");
    }

    public class DomainInfo
    {
        public string Name { get; set; } = "";
        public string FieldType { get; set; } = "";
        public string SubType { get; set; } = "";
        public string Length { get; set; } = "";
        public string Scale { get; set; } = "";
        public bool NotNull { get; set; }
        public string? DefaultValue { get; set; }
    }

    public class TableInfo
    {
        public string Name { get; set; } = "";
        public List<ColumnInfo> Columns { get; set; } = new List<ColumnInfo>();
    }

    public class ColumnInfo
    {
        public string Name { get; set; } = "";
        public string DataType { get; set; } = "";
        public string SubType { get; set; } = "";
        public string Length { get; set; } = "";
        public string Scale { get; set; } = "";
        public bool NotNull { get; set; }
        public string? DefaultValue { get; set; }
    }

    public class ProcedureInfo
    {
        public string Name { get; set; } = "";
        public List<ProcedureParameter> Parameters { get; set; } = new List<ProcedureParameter>();
    }

    public class ProcedureParameter
    {
        public string Name { get; set; } = "";
        public string ParamType { get; set; } = "";
        public string FieldType { get; set; } = "";
        public string SubType { get; set; } = "";
        public string Length { get; set; } = "";
        public string Scale { get; set; } = "";
    }
}

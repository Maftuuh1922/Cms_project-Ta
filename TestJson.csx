using System;
using System.Text.Json;

var obj = new {
    labels = new[] { "A", "B" },
    counts = new[] { 1, 2 }
};

Console.WriteLine(JsonSerializer.Serialize(obj));

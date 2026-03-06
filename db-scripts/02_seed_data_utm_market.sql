-- 02_SEED_DATA_UTM_MARKET.SQL: DATOS SEMILLA (SIMULADOS PARA IN-MEMORY)

INSERT INTO Customers (Nombre, Email) VALUES ('Admin UTM', 'admin@utm.mx');

INSERT INTO Restaurantes (Nombre, Especialidad, HorarioApertura, HorarioCierre) 
VALUES ('Comedor Central', 'Menu del Dia', '08:00:00', '18:00:00');

INSERT INTO Products (Nombre, Stock, Precio) VALUES ('Tacos al Pastor', 100, 45.0000);
INSERT INTO Products (Nombre, Stock, Precio) VALUES ('Coca Cola 600ml', 250, 18.0000);
INSERT INTO Products (Nombre, Stock, Precio) VALUES ('Torta de Jamon', 50, 35.0000);
INSERT INTO Products (Nombre, Stock, Precio) VALUES ('Ensalada Caesar', 30, 60.0000);
INSERT INTO Products (Nombre, Stock, Precio) VALUES ('Agua Natural 1L', 150, 15.0000);

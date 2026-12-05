-- Synthetic local demo data adapted from the Databases I seed layout.
USE DawraDemo;
GO
SET NOCOUNT ON;
GO
IF EXISTS (SELECT 1 FROM dbo.Zone) OR EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    PRINT '*** The tables are not empty. Run EXEC dropAllTables; EXEC createAllTables; first, then run this file again. ***';
    SET NOEXEC ON;
END
GO
    /* ---------------- Zones ---------------- */
    SET IDENTITY_INSERT dbo.Zone ON;
    INSERT INTO dbo.Zone (zone_id, zone_name, delivery_fee) VALUES
        (1, 'Maadi', 20.00),
        (2, 'Zamalek', 25.00),
        (3, 'New Cairo', 30.00),
        (4, 'Heliopolis', 15.00);
    SET IDENTITY_INSERT dbo.Zone OFF;

    /* ---------------- Users: 1-3 admins, 4-11 and 24 partners, 12-16 riders, 17-23 customers ---------------- */
    SET IDENTITY_INSERT dbo.Users ON;
    INSERT INTO dbo.Users (user_id, first_name, middle_name, last_name, username, password, email, dob, account_status) VALUES
        (1, 'Demo', NULL, 'Account 01', 'admin_demo', 'DawraDemo123!', 'admin_demo@example.test', '1995-01-01', 'Active'),
        (2, 'Demo', NULL, 'Account 02', 'user02_demo', 'DawraDemo123!', 'user02_demo@example.test', '1995-01-01', 'Active'),
        (3, 'Demo', NULL, 'Account 03', 'user03_demo', 'DawraDemo123!', 'user03_demo@example.test', '1995-01-01', 'Active'),
        (4, 'Demo', NULL, 'Account 04', 'partner_demo', 'DawraDemo123!', 'partner_demo@example.test', '1995-01-01', 'Active'),
        (5, 'Demo', NULL, 'Account 05', 'user05_demo', 'DawraDemo123!', 'user05_demo@example.test', '1995-01-01', 'Active'),
        (6, 'Demo', NULL, 'Account 06', 'user06_demo', 'DawraDemo123!', 'user06_demo@example.test', '1995-01-01', 'Active'),
        (7, 'Demo', NULL, 'Account 07', 'user07_demo', 'DawraDemo123!', 'user07_demo@example.test', '1995-01-01', 'Active'),
        (8, 'Demo', NULL, 'Account 08', 'user08_demo', 'DawraDemo123!', 'user08_demo@example.test', '1995-01-01', 'Active'),
        (9, 'Demo', NULL, 'Account 09', 'user09_demo', 'DawraDemo123!', 'user09_demo@example.test', '1995-01-01', 'Active'),
        (10, 'Demo', NULL, 'Account 10', 'user10_demo', 'DawraDemo123!', 'user10_demo@example.test', '1995-01-01', 'Active'),
        (11, 'Demo', NULL, 'Account 11', 'user11_demo', 'DawraDemo123!', 'user11_demo@example.test', '1995-01-01', 'Active'),
        (12, 'Demo', NULL, 'Account 12', 'rider_demo', 'DawraDemo123!', 'rider_demo@example.test', '1995-01-01', 'Active'),
        (13, 'Demo', NULL, 'Account 13', 'user13_demo', 'DawraDemo123!', 'user13_demo@example.test', '1995-01-01', 'Active'),
        (14, 'Demo', NULL, 'Account 14', 'user14_demo', 'DawraDemo123!', 'user14_demo@example.test', '1995-01-01', 'Active'),
        (15, 'Demo', NULL, 'Account 15', 'user15_demo', 'DawraDemo123!', 'user15_demo@example.test', '1995-01-01', 'Active'),
        (16, 'Demo', NULL, 'Account 16', 'user16_demo', 'DawraDemo123!', 'user16_demo@example.test', '1995-01-01', 'Active'),
        (17, 'Demo', NULL, 'Account 17', 'customer_demo', 'DawraDemo123!', 'customer_demo@example.test', '1995-01-01', 'Active'),
        (18, 'Demo', NULL, 'Account 18', 'user18_demo', 'DawraDemo123!', 'user18_demo@example.test', '1995-01-01', 'Active'),
        (19, 'Demo', NULL, 'Account 19', 'user19_demo', 'DawraDemo123!', 'user19_demo@example.test', '1995-01-01', 'Active'),
        (20, 'Demo', NULL, 'Account 20', 'user20_demo', 'DawraDemo123!', 'user20_demo@example.test', '1995-01-01', 'Active'),
        (21, 'Demo', NULL, 'Account 21', 'user21_demo', 'DawraDemo123!', 'user21_demo@example.test', '1995-01-01', 'Blacklisted'),
        (22, 'Demo', NULL, 'Account 22', 'user22_demo', 'DawraDemo123!', 'user22_demo@example.test', '1995-01-01', 'Active'),
        (23, 'Demo', NULL, 'Account 23', 'user23_demo', 'DawraDemo123!', 'user23_demo@example.test', '1995-01-01', 'Active'),
        (24, 'Demo', NULL, 'Account 24', 'user24_demo', 'DawraDemo123!', 'user24_demo@example.test', '1995-01-01', 'Active');
    SET IDENTITY_INSERT dbo.Users OFF;

    INSERT INTO dbo.User_Phone (user_id, phone) VALUES
        (1, '00001000001'), (2, '00001000002'), (3, '00001000003'), (4, '00001000004'),
        (5, '00001000005'), (6, '00001000006'), (7, '00001000007'), (8, '00001000008'),
        (9, '00001000009'), (10, '00001000010'), (11, '00001000011'), (12, '00001000012'),
        (13, '00001000013'), (14, '00001000014'), (15, '00001000015'), (16, '00001000016'),
        (17, '00001000017'), (17, '00001000018'), (18, '00001000019'), (19, '00001000020'),
        (20, '00001000021'), (21, '00001000022'), (22, '00001000023'), (23, '00001000024'),
        (24, '00001000025');

    INSERT INTO dbo.Admin (admin_id, role, zone_id) VALUES
        (1, 'Super Admin', NULL),
        (2, 'Zone Admin', 1),
        (3, 'Zone Admin', 2);

    INSERT INTO dbo.Partner (partner_id) VALUES (4), (5), (6), (7), (8), (9), (10), (11), (24);

    INSERT INTO dbo.Rider (rider_id, vehicle_type, plate_no, license_no, is_available, zone_id) VALUES
        (12, 'Motorcycle', 'DEMO-01', 'DEMO-LICENSE-01', 1, 1),
        (13, 'Motorcycle', 'DEMO-02', 'DEMO-LICENSE-02', 1, 1),
        (14, 'Bicycle', 'DEMO-03', 'DEMO-LICENSE-03', 0, 1),
        (15, 'Motorcycle', 'DEMO-04', 'DEMO-LICENSE-04', 1, 2),
        (16, 'Car', 'DEMO-05', 'DEMO-LICENSE-05', 1, 3);

    INSERT INTO dbo.Customer (customer_id, wallet_balance) VALUES
        (17, 500.00),
        (18, 50.00),
        (19, 0.00),
        (20, 100.00),
        (21, 0.00),
        (22, 25.00),
        (23, 0.00);

    /* ---------------- Addresses (exactly one active address per customer) and cards ---------------- */
    SET IDENTITY_INSERT dbo.Address ON;
    INSERT INTO dbo.Address (address_id, description, is_active, customer_id, zone_id) VALUES
        (1, 'Demo address 01', 1, 17, 1),
        (2, 'Demo address 02', 0, 17, 2),
        (3, 'Demo address 03', 0, 17, 2),
        (4, 'Demo address 04', 1, 18, 1),
        (5, 'Demo address 05', 1, 19, 2),
        (6, 'Demo address 06', 1, 20, 3),
        (7, 'Demo address 07', 1, 21, 1),
        (8, 'Demo address 08', 1, 22, 1),
        (9, 'Demo address 09', 0, 20, 4),
        (10, 'Demo address 10', 0, 17, 1),
        (11, 'Demo address 11', 1, 23, 1),
        (12, 'Demo address 12', 0, 20, 3);
    SET IDENTITY_INSERT dbo.Address OFF;

    SET IDENTITY_INSERT dbo.Card ON;
    INSERT INTO dbo.Card (card_id, card_no, card_holder_name, expiration_date, customer_id) VALUES
        (1, '0000000000000001', 'Demo Account', '2035-01-01', 17),
        (2, '0000000000000002', 'Demo Account', '2035-01-01', 17),
        (3, '0000000000000003', 'Demo Account', '2035-01-01', 19),
        (4, '0000000000000004', 'Demo Account', '2035-01-01', 20),
        (5, '0000000000000005', 'Demo Account', '2035-01-01', 18);
    SET IDENTITY_INSERT dbo.Card OFF;

    /* ---------------- Businesses ---------------- */
    SET IDENTITY_INSERT dbo.Business ON;
    INSERT INTO dbo.Business (business_id, name, description, link_website, opening_hour, closing_hour,
                              expected_delivery_time, status, suspension_reason, partner_id, zone_id) VALUES
        (1, 'Nile Kitchen', 'Sample marketplace listing', NULL, '00:00', '00:00', 30, 'Active', NULL, 4, 1),
        (2, 'Cairo Grill', 'Sample marketplace listing', NULL, '00:00', '00:00', 40, 'Active', NULL, 5, 1),
        (3, 'Basil Oven', 'Sample marketplace listing', NULL, '00:00', '00:00', 25, 'Active', NULL, 6, 1),
        (4, 'Palm Table', 'Sample marketplace listing', NULL, '00:00', '00:00', 45, 'Active', NULL, 7, 2),
        (5, 'Demo Care Pharmacy', 'Sample marketplace listing', NULL, '09:00', '21:00', 20, 'Pending', NULL, 8, 2),
        (6, 'Demo Green Pharmacy', 'Sample marketplace listing', NULL, '10:00', '02:00', 35, 'Suspended', 'Hygiene violation', 9, 3),
        (7, 'Garden Bites', 'Sample marketplace listing', NULL, '00:00', '00:00', 50, 'Active', NULL, 10, 3),
        (8, 'Demo City Pharmacy', 'Sample marketplace listing', NULL, '10:00', '23:00', 30, 'Rejected', NULL, 24, 3);
    SET IDENTITY_INSERT dbo.Business OFF;

    INSERT INTO dbo.Business_Phone (business_id, phone) VALUES
        (1, '00002000001'), (1, '00002000002'), (2, '00002000003'), (3, '00002000004'),
        (4, '00002000005'), (5, '00002000006'), (6, '00002000007'), (7, '00002000008'),
        (8, '00002000009');

    INSERT INTO dbo.Restaurant (business_id, cuisine_type, food_category) VALUES
        (1, 'Egyptian',  'Fast Food'),
        (2, 'Italian',   'Pizza'),
        (4, 'Japanese',  'Seafood'),
        (6, 'Egyptian',  'Desserts'),
        (7, 'Egyptian',  'Grills'),
        (8, 'Egyptian',  'Desserts');

    INSERT INTO dbo.Pharmacy (business_id, pharmacy_type) VALUES
        (3, 'Retail'),
        (5, 'Retail');

    /* ---------------- Blacklist: customer 21 was blacklisted by Zone Admin 2 ---------------- */
    INSERT INTO dbo.Blacklist (customer_id, admin_id, reason) VALUES
        (21, 2, 'Repeated payment disputes');

    /* ---------------- Products ---------------- */
    SET IDENTITY_INSERT dbo.Product ON;
    INSERT INTO dbo.Product (product_id, name, description, category, price, discount_amount, is_available, business_id) VALUES
        (1,  'Koshary Large',       'Large koshary box',        'Main Dishes', 60.00,  0.00,  1, 1),
        (2,  'Koshary Small',       'Small koshary box',        'Main Dishes', 40.00,  0.00,  1, 1),
        (3,  'Rice Pudding',        'Creamy rice pudding',      'Desserts',    25.00,  5.00,  1, 1),
        (4,  'Feteer',              'Egyptian pastry',          'Main Dishes', 80.00,  0.00,  0, 1),
        (5,  'Margherita Pizza',    'Tomato and mozzarella',    'Pizza',       120.00, 20.00, 1, 2),
        (6,  'Pepperoni Pizza',     'Spicy pepperoni',          'Pizza',       150.00, 0.00,  1, 2),
        (7,  'Tiramisu',            'Italian dessert',          'Desserts',    70.00,  0.00,  1, 2),
        (8,  'Panadol Extra',       'Pain relief, 24 tablets',  'Painkillers', 45.00,  0.00,  1, 3),
        (9,  'Vitamin C',           '1000 mg, 30 tablets',      'Vitamins',    90.00,  10.00, 1, 3),
        (10, 'Hand Sanitizer',      '250 ml',                   'Hygiene',     30.00,  0.00,  1, 3),
        (11, 'Salmon Roll',         '8 pieces',                 'Sushi',       180.00, 0.00,  1, 4),
        (12, 'Miso Soup',           'Hot soup',                 'Soups',       50.00,  0.00,  1, 4),
        (13, 'Green Tea Ice Cream', '2 scoops',                 'Desserts',    60.00,  0.00,  1, 4),
        (14, 'Aspirin',             '100 mg, 20 tablets',       'Painkillers', 20.00,  0.00,  1, 5),
        (15, 'Basbousa',            'Semolina cake',            'Desserts',    35.00,  0.00,  0, 6),
        (16, 'Mixed Grill',         'Kofta, kebab and chicken', 'Grill',       220.00, 0.00,  1, 7),
        (17, 'Kofta Sandwich',      'Grilled kofta',            'Sandwiches',  55.00,  0.00,  1, 7),
        (18, 'Hawawshi',            'Spiced meat bread',        'Main Dishes', 50.00,  0.00,  1, 1),
        (19, 'Face Mask',           'Box of 10',                'Hygiene',     15.00,  0.00,  1, 3),
        (20, 'Konafa',              'Cheese konafa',            'Desserts',    40.00,  0.00,  1, 8);
    SET IDENTITY_INSERT dbo.Product OFF;

    INSERT INTO dbo.Favorite_Business (customer_id, business_id) VALUES (17, 1), (18, 6);
    INSERT INTO dbo.Favorite_Product (customer_id, product_id) VALUES (17, 5), (19, 15);

    /* ---------------- Vouchers (Unused or Used; vouchers of a blacklisted customer are deleted) ---------------- */
    SET IDENTITY_INSERT dbo.Voucher ON;
    INSERT INTO dbo.Voucher (voucher_id, promo_code, is_percentage, amount, expiry_date, status, customer_id) VALUES
        (1, 'SARA30',    0, 30.00, '2027-06-30', 'Used',    18),
        (2, 'OMAR10',    1, 10.00, '2027-06-30', 'Used',    19),
        (3, 'WELCOME50', 0, 50.00, '2030-12-31', 'Unused',  17),
        (4, 'SAVE10',    1, 10.00, '2030-12-31', 'Unused',  17),
        (5, 'NOUR15',    0, 15.00, '2030-12-31', 'Used',    22),
        (6, 'OLD20',     0, 20.00, '2025-01-01', 'Unused',  20),
        (7, 'SARA25',    1, 25.00, '2030-12-31', 'Unused',  18);
    SET IDENTITY_INSERT dbo.Voucher OFF;

    /* ---------------- Carts: 1-8 checked out (orders 1-8), 9-15 active (at most one per address) ---------------- */
    SET IDENTITY_INSERT dbo.Cart ON;
    INSERT INTO dbo.Cart (cart_id, status, created_at, customer_id, address_id) VALUES
        (1,  'Checked Out', '2026-09-01 11:50', 17, 1),
        (2,  'Checked Out', '2026-09-02 18:50', 18, 4),
        (3,  'Checked Out', '2026-09-05 12:50', 19, 5),
        (4,  'Checked Out', '2026-09-10 19:50', 21, 7),
        (5,  'Checked Out', '2026-09-15 13:50', 20, 6),
        (6,  'Checked Out', '2026-09-20 17:50', 17, 1),
        (7,  'Checked Out', '2026-09-21 09:50', 18, 4),
        (8,  'Checked Out', '2026-09-21 10:50', 22, 8),
        (9,  'Active',      '2026-09-25 10:00', 17, 1),
        (10, 'Active',      '2026-09-25 10:00', 18, 4),
        (11, 'Active',      '2026-09-25 10:00', 19, 5),
        (12, 'Active',      '2026-09-25 10:00', 21, 7),
        (13, 'Active',      '2026-09-25 10:00', 20, 6),
        (14, 'Active',      '2026-09-25 10:00', 22, 8),
        (15, 'Active',      '2026-09-25 10:00', 17, 3);
    SET IDENTITY_INSERT dbo.Cart OFF;

    INSERT INTO dbo.CartItem (cart_id, product_id, quantity, notes, unit_price) VALUES
        (1, 1, 2, 'Extra sauce', 60.00),
        (1, 5, 1, NULL,          100.00),
        (2, 8, 2, NULL,          45.00),
        (2, 3, 2, NULL,          20.00),
        (3, 11, 1, NULL,         180.00),
        (3, 12, 2, 'No onions',  50.00),
        (4, 7, 1, NULL,          70.00),
        (5, 16, 1, NULL,         220.00),
        (5, 15, 2, NULL,         35.00),
        (6, 2, 3, NULL,          40.00),
        (6, 10, 1, NULL,         30.00),
        (7, 9, 1, NULL,          80.00),
        (8, 6, 1, NULL,          150.00),
        (9, 1, 1, 'Extra sauce', NULL),
        (9, 8, 2, NULL,          NULL),
        (11, 12, 1, NULL,        NULL),
        (12, 1, 1, NULL,         NULL),
        (13, 17, 2, NULL,        NULL),
        (14, 4, 1, NULL,         NULL),
        (15, 11, 1, NULL,        NULL);

    /* ---------------- Orders, suborders, deliveries, payments, feedback ---------------- */
    SET IDENTITY_INSERT dbo.Orders ON;
    INSERT INTO dbo.Orders (order_id, order_date, status, discount_amount, total_amount, cart_id, zone_id, voucher_id) VALUES
        (1, '2026-09-01 12:00', 'Delivered',   0.00,  260.00, 1, 1, NULL),
        (2, '2026-09-02 19:00', 'Delivered',   30.00, 140.00, 2, 1, 1),
        (3, '2026-09-05 13:00', 'Delivered',   28.00, 277.00, 3, 2, 2),
        (4, '2026-09-10 20:00', 'Cancelled',   0.00,  90.00,  4, 1, NULL),
        (5, '2026-09-15 14:00', 'Delivered',   0.00,  350.00, 5, 3, NULL),
        (6, '2026-09-20 18:00', 'In Progress', 0.00,  190.00, 6, 1, NULL),
        (7, '2026-09-21 10:00', 'Placed',      0.00,  100.00, 7, 1, NULL),
        (8, '2026-09-21 11:00', 'Placed',      15.00, 155.00, 8, 1, 5);
    SET IDENTITY_INSERT dbo.Orders OFF;

    SET IDENTITY_INSERT dbo.SubOrder ON;
    INSERT INTO dbo.SubOrder (suborder_id, status, total_price, delivery_fee, order_id, business_id) VALUES
        (1,  'Delivered', 120.00, 20.00, 1, 1),
        (2,  'Delivered', 100.00, 20.00, 1, 2),
        (3,  'Delivered', 90.00,  20.00, 2, 3),
        (4,  'Delivered', 40.00,  20.00, 2, 1),
        (5,  'Delivered', 280.00, 25.00, 3, 4),
        (6,  'Cancelled', 70.00,  20.00, 4, 2),
        (7,  'Delivered', 220.00, 30.00, 5, 7),
        (8,  'Cancelled', 70.00,  30.00, 5, 6),
        (9,  'Picked Up', 120.00, 20.00, 6, 1),
        (10, 'Assigned',  30.00,  20.00, 6, 3),
        (11, 'Assigned',  80.00,  20.00, 7, 3),
        (12, 'Assigned',  150.00, 20.00, 8, 2);
    SET IDENTITY_INSERT dbo.SubOrder OFF;

    SET IDENTITY_INSERT dbo.Delivery ON;
    INSERT INTO dbo.Delivery (delivery_id, assigned_at, picked_up_at, delivered_at, tracking_time, rider_rating, suborder_id, rider_id) VALUES
        (1,  '2026-09-01 12:00', '2026-09-01 12:10', '2026-09-01 12:40', 30,   5,    1,  12),
        (2,  '2026-09-01 12:00', '2026-09-01 12:15', '2026-09-01 12:35', 20,   4,    2,  13),
        (3,  '2026-09-02 19:00', '2026-09-02 19:05', '2026-09-02 19:30', 25,   4,    3,  12),
        (4,  '2026-09-02 19:00', '2026-09-02 19:10', '2026-09-02 19:25', 15,   NULL, 4,  13),
        (5,  '2026-09-05 13:00', '2026-09-05 13:10', '2026-09-05 13:45', 35,   5,    5,  15),
        (6,  '2026-09-10 20:00', NULL,               NULL,               NULL, NULL, 6,  12),
        (7,  '2026-09-15 14:00', '2026-09-15 14:20', '2026-09-15 15:00', 40,   3,    7,  16),
        (8,  '2026-09-15 14:00', NULL,               NULL,               NULL, NULL, 8,  16),
        (9,  '2026-09-20 18:00', '2026-09-20 18:20', NULL,               NULL, NULL, 9,  12),
        (10, '2026-09-20 18:00', NULL,               NULL,               NULL, NULL, 10, 13),
        (11, '2026-09-21 10:00', NULL,               NULL,               NULL, NULL, 11, 12),
        (12, '2026-09-21 11:00', NULL,               NULL,               NULL, NULL, 12, 13);
    SET IDENTITY_INSERT dbo.Delivery OFF;

    SET IDENTITY_INSERT dbo.Payment ON;
    INSERT INTO dbo.Payment (payment_id, amount, currency, method, transaction_date, refunded_amount, order_id, card_id) VALUES
        (1, 260.00, 'EGP', 'Card',   '2026-09-01 12:00', 0.00,   1, 1),
        (2, 140.00, 'EGP', 'Wallet', '2026-09-02 19:00', 0.00,   2, NULL),
        (3, 277.00, 'EGP', 'Card',   '2026-09-05 13:00', 0.00,   3, 3),
        (4, 90.00,  'EGP', 'Cash',   '2026-09-10 20:00', 90.00,  4, NULL),
        (5, 350.00, 'EGP', 'Card',   '2026-09-15 14:00', 100.00, 5, 4),
        (6, 190.00, 'EGP', 'Card',   '2026-09-20 18:00', 0.00,   6, 1),
        (7, 100.00, 'EGP', 'Cash',   '2026-09-21 10:00', 0.00,   7, NULL),
        (8, 155.00, 'EGP', 'Wallet', '2026-09-21 11:00', 0.00,   8, NULL);
    SET IDENTITY_INSERT dbo.Payment OFF;

    SET IDENTITY_INSERT dbo.Feedback ON;
    INSERT INTO dbo.Feedback (feedback_id, headline, description, rating, feedback_date, suborder_id) VALUES
        (1, 'Great koshary',   'Hot and tasty',              5, '2026-09-01 13:00', 1),
        (2, 'Fast delivery',   'Medicine arrived quickly',   4, '2026-09-02 20:00', 3),
        (3, 'Too sweet',       'Rice pudding was too sweet', 2, '2026-09-02 20:05', 4),
        (4, 'Excellent sushi', 'Fresh fish',                 5, '2026-09-05 14:30', 5),
        (5, 'Good grill',      'Generous portions',          4, '2026-09-15 16:00', 7);
    SET IDENTITY_INSERT dbo.Feedback OFF;
PRINT 'Seed data loaded.';
GO
SET NOEXEC OFF;
GO

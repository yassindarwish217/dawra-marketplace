-- Every change to an order part is recorded, so customers, stores and riders can see a timeline and
-- pages can update live. Admin actions are recorded in an audit log.
CREATE TABLE dbo.OrderEvent (
    event_id BIGINT IDENTITY PRIMARY KEY,
    order_id INT NOT NULL REFERENCES dbo.Orders(order_id),
    suborder_id INT NULL REFERENCES dbo.SubOrder(suborder_id),
    status NVARCHAR(20) NOT NULL,
    happened_at DATETIME NOT NULL DEFAULT GETDATE()
);
CREATE INDEX IX_OrderEvent_Order ON dbo.OrderEvent(order_id, event_id);
CREATE INDEX IX_OrderEvent_SubOrder ON dbo.OrderEvent(suborder_id, event_id);

CREATE TABLE dbo.AdminAudit (
    audit_id BIGINT IDENTITY PRIMARY KEY,
    admin_id INT NOT NULL REFERENCES dbo.Admin(admin_id),
    action NVARCHAR(100) NOT NULL,
    details NVARCHAR(1000) NULL,
    happened_at DATETIME NOT NULL DEFAULT GETDATE()
);
CREATE INDEX IX_AdminAudit_Time ON dbo.AdminAudit(happened_at DESC);
GO
-- Start each existing part's timeline with what is already known.
INSERT INTO dbo.OrderEvent (order_id, suborder_id, status, happened_at)
SELECT s.order_id, s.suborder_id, 'Placed', o.order_date FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id;
INSERT INTO dbo.OrderEvent (order_id, suborder_id, status, happened_at)
SELECT s.order_id, s.suborder_id, 'Assigned', d.assigned_at FROM dbo.SubOrder s JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id;
INSERT INTO dbo.OrderEvent (order_id, suborder_id, status, happened_at)
SELECT s.order_id, s.suborder_id, 'Picked Up', d.picked_up_at FROM dbo.SubOrder s JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id WHERE d.picked_up_at IS NOT NULL;
INSERT INTO dbo.OrderEvent (order_id, suborder_id, status, happened_at)
SELECT s.order_id, s.suborder_id, 'Delivered', d.delivered_at FROM dbo.SubOrder s JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id WHERE d.delivered_at IS NOT NULL;
INSERT INTO dbo.OrderEvent (order_id, suborder_id, status, happened_at)
SELECT s.order_id, s.suborder_id, 'Cancelled', o.order_date FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id = s.order_id WHERE s.status = 'Cancelled';

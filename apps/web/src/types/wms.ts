export interface UserProfile {
  id: string;
  username: string;
  email: string;
  fullName: string;
  role: 'WarehouseOperator' | 'QcAnalyst' | 'QaOfficer' | 'WarehouseManager' | 'Admin';
  department: string;
  isActive: boolean;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAtUtc: string;
  user: UserProfile;
}

export interface DashboardSummary {
  totalMaterials: number;
  totalActiveBatches: number;
  quarantineBatches: number;
  expiringWithin30Days: number;
  openExcursionAlerts: number;
  pendingPickOrders: number;
}

export interface Material {
  id: string;
  sku: string;
  name: string;
  genericName?: string;
  type: number;
  requiredStorage: number;
  unitOfMeasure: string;
  minStockLevel: number;
  reorderPoint: number;
  shelfLifeDays: number;
}

export interface BatchLot {
  id: string;
  batchNumber: string;
  supplierLotNumber?: string;
  materialId: string;
  materialSku: string;
  materialName: string;
  storageBinId?: string;
  binCode?: string;
  zoneName?: string;
  initialQuantity: number;
  availableQuantity: number;
  reservedQuantity: number;
  unitOfMeasure: string;
  status: number; // 1=Quarantine, 2=QcTesting, 3=Approved, 4=OnHold, 5=Rejected, 6=Exhausted, 7=Expired
  manufacturedDateUtc: string;
  expiryDateUtc: string;
  coaReference?: string;
}

export const BATCH_STATUS_LABELS: Record<number, string> = {
  1: 'Quarantine',
  2: 'QcTesting',
  3: 'Approved',
  4: 'OnHold',
  5: 'Rejected',
  6: 'Exhausted',
  7: 'Expired'
};

export interface AgentChatResponse {
  agentName: string;
  reply: string;
  timestampUtc: string;
}

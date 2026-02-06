using System;

namespace csharp_port
{
    public struct FilterResult
    {
        // 标准字段
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        
        // 兼容同事的旧字段名（自动映射）
        public double XEast { get => X; set => X = value; }
        public double YNorth { get => Y; set => Y = value; }
        public double ZDeep { get => Z; set => Z = value; }
        
        public bool IsOutlier { get; set; }
        public double Sigma { get; set; }
    }

    public class KFORFilter
    {
        private double[] _xk;
        private double[,] _Pk;
        private double _sigmaAcc;
        private double _maxSpeed;
        private double[,] _R;
        private bool _forceOutlier;

        private const double BaseSigmaAcc = 0.05;
        private const double BaseMaxSpeed = 1.0;
        private const double BaseAngularAccuracy = 0.25;
        private const double MinSigmaMeas = 0.1;

        public double MaxSpeedThreshold
        {
            get { return _maxSpeed; }
            set { _maxSpeed = value; }
        }

        public void Init(double initialX, double initialY, double initialZ, 
                         double maxAllowedSpeed = 1.0, double smoothnessFactor = 1.0)
        {
            _sigmaAcc = BaseSigmaAcc * smoothnessFactor;
            _maxSpeed = BaseMaxSpeed * maxAllowedSpeed;
            _forceOutlier = false;

            _xk = new double[6];
            _xk[0] = initialX; _xk[1] = 0;
            _xk[2] = initialY; _xk[3] = 0;
            _xk[4] = initialZ; _xk[5] = 0;

            _Pk = new double[6, 6];
            for (int i = 0; i < 6; i++) _Pk[i, i] = 100.0;

            double initialSlantRange = Math.Sqrt(initialX*initialX + initialY*initialY + initialZ*initialZ);
            UpdateR(initialSlantRange);
        }

        private void UpdateR(double slantD)
        {
            if (slantD < 1.0) slantD = 1.0;
            
            double sinAng = Math.Sin(BaseAngularAccuracy * Math.PI / 180.0);
            double dynamicSigma = Math.Max(MinSigmaMeas, slantD * sinAng);
            
            double rVal = dynamicSigma * dynamicSigma;
            _R = new double[3, 3];
            _R[0, 0] = rVal;
            _R[1, 1] = rVal;
            _R[2, 2] = rVal;
        }

        public FilterResult Step(double zX, double zY, double zZ, double dt)
        {
            double slantD = Math.Sqrt(zX*zX + zY*zY + zZ*zZ);
            return Step(zX, zY, zZ, slantD, dt);
        }

        public void SetForceOutlier(bool force)
        {
            _forceOutlier = force;
        }

        public FilterResult Step(double zX, double zY, double zZ, double slantD, double dt)
        {
            UpdateR(slantD);

            double lastX = _xk[0];
            double lastY = _xk[2];
            double lastZ = _xk[4];

            bool isOutlier = false;

            if (_forceOutlier || double.IsNaN(zX) || double.IsNaN(zY) || double.IsNaN(zZ))
            {
                isOutlier = true;
            }
            _forceOutlier = false;

            double[] xk_pred = new double[6];
            xk_pred[0] = _xk[0] + _xk[1] * dt;
            xk_pred[1] = _xk[1];
            xk_pred[2] = _xk[2] + _xk[3] * dt;
            xk_pred[3] = _xk[3];
            xk_pred[4] = _xk[4] + _xk[5] * dt;
            xk_pred[5] = _xk[5];

            double qVar = _sigmaAcc * _sigmaAcc;
            double dt2 = dt * dt;
            double dt3 = dt2 * dt;
            double q11 = (dt3 / 3.0) * qVar;
            double q12 = (dt2 / 2.0) * qVar;
            double q21 = q12;
            double q22 = dt * qVar;

            double[,] Q = new double[6, 6];
            Q[0, 0] = q11; Q[0, 1] = q12;
            Q[1, 0] = q21; Q[1, 1] = q22;
            Q[2, 2] = q11; Q[2, 3] = q12;
            Q[3, 2] = q21; Q[3, 3] = q22;
            Q[4, 4] = q11; Q[4, 5] = q12;
            Q[5, 4] = q21; Q[5, 5] = q22;

            double[,] F = Identity(6);
            F[0, 1] = dt; F[2, 3] = dt; F[4, 5] = dt;
            
            double[,] Pk_pred = Add(Multiply(Multiply(F, _Pk), Transpose(F)), Q);

            double zX_pred = xk_pred[0];
            double zY_pred = xk_pred[2];
            double zZ_pred = xk_pred[4];

            double[] xk_new;
            double[,] Pk_new;
            double outX, outY, outZ;

            if (isOutlier)
            {
                xk_new = xk_pred;
                Pk_new = Pk_pred;
                outX = zX_pred;
                outY = zY_pred;
                outZ = zZ_pred;
            }
            else
            {
                double innX = zX - zX_pred;
                double innY = zY - zY_pred;
                double innZ = zZ - zZ_pred;

                double[,] S = new double[3, 3];
                S[0, 0] = Pk_pred[0, 0] + _R[0, 0]; S[0, 1] = Pk_pred[0, 2]; S[0, 2] = Pk_pred[0, 4];
                S[1, 0] = Pk_pred[2, 0]; S[1, 1] = Pk_pred[2, 2] + _R[1, 1]; S[1, 2] = Pk_pred[2, 4];
                S[2, 0] = Pk_pred[4, 0]; S[2, 1] = Pk_pred[4, 2]; S[2, 2] = Pk_pred[4, 4] + _R[2, 2];

                double[,] S_inv = Invert3x3(S);

                double[,] PHt = new double[6, 3];
                for(int i=0; i<6; i++)
                {
                    PHt[i, 0] = Pk_pred[i, 0];
                    PHt[i, 1] = Pk_pred[i, 2];
                    PHt[i, 2] = Pk_pred[i, 4];
                }

                double[,] K = Multiply(PHt, S_inv);

                xk_new = new double[6];
                for(int i=0; i<6; i++)
                {
                    xk_new[i] = xk_pred[i] + (K[i, 0] * innX + K[i, 1] * innY + K[i, 2] * innZ);
                }

                double[,] KH = new double[6, 6];
                for(int i=0; i<6; i++)
                {
                    KH[i, 0] = K[i, 0];
                    KH[i, 2] = K[i, 1];
                    KH[i, 4] = K[i, 2];
                }
                
                double[,] I_KH = Subtract(Identity(6), KH);
                Pk_new = Multiply(I_KH, Pk_pred);

                outX = xk_new[0];
                outY = xk_new[2];
                outZ = xk_new[4];
            }

            for(int i=0; i<6; i++)
                for(int j=0; j<i; j++)
                {
                    double avg = (Pk_new[i, j] + Pk_new[j, i]) / 2.0;
                    Pk_new[i, j] = avg;
                    Pk_new[j, i] = avg;
                }

            _xk = xk_new;
            _Pk = Pk_new;

            double varPos = _Pk[0, 0] + _Pk[2, 2] + _Pk[4, 4];
            double sigma = Math.Sqrt(varPos);

            return new FilterResult { X = outX, Y = outY, Z = outZ, IsOutlier = isOutlier, Sigma = sigma };
        }

        private double[,] Identity(int n)
        {
            double[,] I = new double[n, n];
            for (int i = 0; i < n; i++) I[i, i] = 1.0;
            return I;
        }

        private double[,] Add(double[,] A, double[,] B)
        {
            int r = A.GetLength(0);
            int c = A.GetLength(1);
            double[,] R = new double[r, c];
            for (int i = 0; i < r; i++)
                for (int j = 0; j < c; j++)
                    R[i, j] = A[i, j] + B[i, j];
            return R;
        }

        private double[,] Subtract(double[,] A, double[,] B)
        {
            int r = A.GetLength(0);
            int c = A.GetLength(1);
            double[,] R = new double[r, c];
            for (int i = 0; i < r; i++)
                for (int j = 0; j < c; j++)
                    R[i, j] = A[i, j] - B[i, j];
            return R;
        }

        private double[,] Multiply(double[,] A, double[,] B)
        {
            int rA = A.GetLength(0);
            int cA = A.GetLength(1);
            int rB = B.GetLength(0);
            int cB = B.GetLength(1);
            if (cA != rB) throw new Exception("Matrix dimension mismatch");

            double[,] R = new double[rA, cB];
            for (int i = 0; i < rA; i++)
                for (int j = 0; j < cB; j++)
                {
                    double sum = 0;
                    for (int k = 0; k < cA; k++) sum += A[i, k] * B[k, j];
                    R[i, j] = sum;
                }
            return R;
        }

        private double[,] Transpose(double[,] A)
        {
            int r = A.GetLength(0);
            int c = A.GetLength(1);
            double[,] T = new double[c, r];
            for (int i = 0; i < r; i++)
                for (int j = 0; j < c; j++)
                    T[j, i] = A[i, j];
            return T;
        }

        private double[,] Invert3x3(double[,] A)
        {
            double det = A[0, 0] * (A[1, 1] * A[2, 2] - A[2, 1] * A[1, 2]) -
                         A[0, 1] * (A[1, 0] * A[2, 2] - A[1, 2] * A[2, 0]) +
                         A[0, 2] * (A[1, 0] * A[2, 1] - A[1, 1] * A[2, 0]);
            
            double invDet = 1.0 / det;
            double[,] R = new double[3, 3];

            R[0, 0] = (A[1, 1] * A[2, 2] - A[2, 1] * A[1, 2]) * invDet;
            R[0, 1] = (A[0, 2] * A[2, 1] - A[0, 1] * A[2, 2]) * invDet;
            R[0, 2] = (A[0, 1] * A[1, 2] - A[0, 2] * A[1, 1]) * invDet;
            
            R[1, 0] = (A[1, 2] * A[2, 0] - A[1, 0] * A[2, 2]) * invDet;
            R[1, 1] = (A[0, 0] * A[2, 2] - A[0, 2] * A[2, 0]) * invDet;
            R[1, 2] = (A[1, 0] * A[0, 2] - A[0, 0] * A[1, 2]) * invDet;
            
            R[2, 0] = (A[1, 0] * A[2, 1] - A[2, 0] * A[1, 1]) * invDet;
            R[2, 1] = (A[2, 0] * A[0, 1] - A[0, 0] * A[2, 1]) * invDet;
            R[2, 2] = (A[0, 0] * A[1, 1] - A[1, 0] * A[0, 1]) * invDet;

            return R;
        }
    }
}
